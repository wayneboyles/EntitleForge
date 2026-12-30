using System.Threading.RateLimiting;

using EntitleForge.Admin.Api;
using EntitleForge.Admin.Data;
using EntitleForge.Admin.Data.Entities;
using EntitleForge.Admin.Settings;
using EntitleForge.Admin.Utils;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EntitleForge.Admin.Portal;

/// <summary>
/// Sets up the customer portal: its settings, sign-in services, cookie, policy, rate limiting and endpoints.
/// </summary>
public static class PortalSetup
{
    /// <summary>
    /// Adds the customer portal's services.
    /// </summary>
    /// <param name="services">The app's services.</param>
    /// <param name="configuration">The app's configuration; only the portal's port is read from it.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddCustomerPortal(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PortalOptions>(configuration.GetSection("Portal"));

        services.TryAddSingleton<SettingsStore>();
        services.AddSingleton<PortalSettingsImport>();
        services.AddSingleton<PortalSignInQueue>();
        services.AddSingleton<PortalSignInService>();
        services.AddSingleton<PortalActivityLog>();
        services.AddHostedService<PortalSignInWorker>();

        // Customers get their own cookie, separate from staff accounts: a customer session can never open the admin
        // pages, and the admin's sign-in is not a customer session.
        services.AddAuthentication().AddCookie(PortalDefaults.Scheme, o =>
        {
            o.Cookie.Name = ".LicensePortal.Auth";
            o.Cookie.Path = "/portal";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Lax; // so a link to the portal from an email client arrives signed in
            o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            // How long it lasts is a setting: see PortalSignInService.SignInAsync.
            o.SlidingExpiration = false;
            o.LoginPath = "/portal/sign-in";
            o.AccessDeniedPath = "/portal/sign-in";
            o.ReturnUrlParameter = "_"; // the portal has one page to go back to
        });

        services.AddAuthorizationBuilder().AddPolicy(PortalDefaults.Policy, p => p
            .AddAuthenticationSchemes(PortalDefaults.Scheme).RequireAuthenticatedUser().RequireClaim(PortalDefaults.EmailClaim));

        services.AddRateLimiter(o =>
        {
            // Form posts only; viewing the pages isn't limited.
            o.AddPolicy(PortalDefaults.RateLimitPolicy, ctx =>
            {
                if (!HttpMethods.IsPost(ctx.Request.Method))
                {
                    return RateLimitPartition.GetNoLimiter(("view", 0));
                }

                // The limit is part of the key, because a limiter that exists keeps the limit it was made with.
                var limit = Current(ctx).SignInPostsPerMinute;
                return RateLimitPartition.GetFixedWindowLimiter((ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown", limit),
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = TimeSpan.FromMinutes(1) });
            });
            // A message of its own, so the portal's "page not found" page doesn't take its place.
            o.OnRejected = async (context, ct) =>
            {
                if (IsPortal(context.HttpContext))
                {
                    await context.HttpContext.Response.WriteAsync("Too many attempts. Wait a minute, then go back and try again.", ct);
                }
            };
        });
        return services;
    }

    /// <summary>
    /// Checks whether a request is for the customer portal.
    /// </summary>
    /// <param name="ctx">The request.</param>
    /// <returns>True for paths under /portal.</returns>
    public static bool IsPortal(HttpContext ctx) => ctx.Request.Path.StartsWithSegments("/portal");

    /// <summary>
    /// Gets the portal settings for this request, which <see cref="UsePublicEndpointGuards"/> read when it came in.
    /// </summary>
    /// <param name="ctx">A request for the portal.</param>
    /// <returns>The settings.</returns>
    public static PortalSettings Current(HttpContext ctx) => ctx.Features.GetRequiredFeature<PortalSettings>();

    /// <summary>
    /// Middleware that must run early: trusted proxy headers; the API and portal ports serve only the API or the portal;
    /// the portal requires HTTPS from other machines and is never cached.
    /// </summary>
    /// <param name="app">The app.</param>
    /// <returns>The same app.</returns>
    public static WebApplication UsePublicEndpointGuards(this WebApplication app)
    {
        var api = app.Configuration.GetSection("Api").Get<ApiOptions>() ?? new ApiOptions();
        var portalPort = app.Configuration.GetSection("Portal").Get<PortalOptions>()?.Port;
        var settings = app.Services.GetRequiredService<SettingsStore>();
        if (api.KnownProxies.Length > 0)
        {
            app.UseForwardedHeaders();
        }

        var warnedAboutProxy = 0;
        app.Use(async (ctx, next) =>
        {
            if (LocalRequest.IsFromUnknownProxy(ctx) && Interlocked.Exchange(ref warnedAboutProxy, 1) == 0)
            {
                app.Logger.LogWarning("A reverse proxy on this machine is not listed in Api:KnownProxies, so its visitors' addresses and use of HTTPS are unknown. "
                    + "While they require HTTPS, the portal and the API refuse them until {Proxy} is added", ctx.Connection.RemoteIpAddress);
            }

            var path = ctx.Request.Path;
            // The portal's port stays reserved while the portal is off: it may be public, and must never serve the staff pages.
            // Ports are checked by the port the connection arrived on, which a caller can't fake (unlike the Host header).
            var port = ctx.Connection.LocalPort;
            bool onApiPort = api.Port == port, onPortalPort = portalPort == port;
            if ((onApiPort || onPortalPort)
                && !(onApiPort && path.StartsWithSegments("/api"))
                && !(onPortalPort && (IsPortal(ctx) || IsStyleOrScript(path))))
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            if (IsPortal(ctx))
            {
                var portal = (await settings.GetAsync<PortalSettings>(ctx.RequestAborted)).Value;
                ctx.Features.Set(portal);
                if (!portal.Enabled)
                {
                    ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                    return;
                }
                if (portal.RequireHttps && !ctx.Request.IsHttps && !LocalRequest.IsLocal(ctx))
                {
                    ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
                    await ctx.Response.WriteAsync("The customer portal is only available over HTTPS.");
                    return;
                }
                ctx.Response.Headers.CacheControl = "no-store"; // pages show license keys
            }
            await next();
        });
        return app;
    }

    // What the portal's pages load: Tabler, the app's style sheets and the Blazor script (not the /_blazor connection).
    private static bool IsStyleOrScript(PathString path) =>
        path.StartsWithSegments("/lib") || path.StartsWithSegments("/_framework")
        || (path.Value is { } v && v.LastIndexOf('/') == 0 && v.EndsWith(".css", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Maps the portal endpoints that are not pages: the license file download, the logo and sign-out.
    /// </summary>
    /// <param name="endpoints">The app's endpoint routes.</param>
    /// <returns>The same endpoint route builder.</returns>
    public static IEndpointRouteBuilder MapPortalEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/portal/licenses/{id:guid}/download", async Task<IResult> (Guid id, HttpContext http, IDbContextFactory<AdminDbContext> dbFactory, PortalActivityLog activity) =>
        {
            var email = http.User.FindFirst(PortalDefaults.EmailClaim)!.Value;
            await using var db = await dbFactory.CreateDbContextAsync();
            var license = await PortalSignInService.LicensesFor(db, email).AsNoTracking().Include(l => l.Product)
                .SingleOrDefaultAsync(l => l.Id == id && l.RevokedUtc == null && l.Key != "");
            if (license is null)
            {
                return TypedResults.NotFound(); // also for someone else's license: don't confirm it exists
            }

            await activity.RecordAsync(PortalActivityKind.LicenseDownloaded, email, http, license.Id, $"{license.Product.Name} license file");
            var content = System.Text.Encoding.UTF8.GetBytes(license.Key + Environment.NewLine);
            return TypedResults.File(content, "text/plain", $"{license.Product.Code}-license-{id.ToString("N")[..8]}.lic");
        })
        .RequireAuthorization(PortalDefaults.Policy)
        .ExcludeFromDescription();

        // Below /portal, so that it works on a port that only serves the portal.
        endpoints.MapGet("/portal/logo", async Task<IResult> (HttpContext http, SettingsStore settings) =>
        {
            var logo = (await settings.GetAsync<PortalBranding>(http.RequestAborted)).Value.DecodeLogo();
            if (logo is null || PortalBranding.ImageType(logo) is not { } type)
            {
                return TypedResults.NotFound();
            }

            http.Response.Headers.CacheControl = "public, max-age=86400"; // the address changes with the logo
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return TypedResults.File(logo, type);
        })
        .AllowAnonymous()
        .ExcludeFromDescription();

        endpoints.MapPost("/portal/sign-out", async Task<IResult> (HttpContext http, IAntiforgery antiforgery, PortalActivityLog activity) =>
        {
            var result = await http.AuthenticateAsync(PortalDefaults.Scheme);
            if (result.Principal is not { } customer)
            {
                return TypedResults.LocalRedirect("~/portal/sign-in"); // the session has already ended
            }

            // The form's token was made for the customer. The request's own user is the staff account, if any, for which it isn't valid.
            http.User = customer;
            if (!await antiforgery.IsRequestValidAsync(http))
            {
                return TypedResults.BadRequest();
            }

            if (customer.FindFirst(PortalDefaults.EmailClaim)?.Value is { } email)
            {
                await activity.RecordAsync(PortalActivityKind.SignedOut, email, http);
            }

            await http.SignOutAsync(PortalDefaults.Scheme);
            return TypedResults.LocalRedirect("~/portal/sign-in");
        })
        .DisableAntiforgery() // validated explicitly above
        .ExcludeFromDescription();
        return endpoints;
    }
}
