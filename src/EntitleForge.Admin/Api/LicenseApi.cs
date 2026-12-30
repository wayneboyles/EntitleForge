using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;

using EntitleForge.Admin.Api.Authentication;
using EntitleForge.Admin.Api.Contracts;
using EntitleForge.Admin.Data;
using EntitleForge.Admin.Data.Entities;
using EntitleForge.Admin.Portal;
using EntitleForge.Admin.Services;
using EntitleForge.Admin.Settings;
using EntitleForge.Keys;

using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using IPNetwork = System.Net.IPNetwork;

namespace EntitleForge.Admin.Api;

/// <summary>
/// The licensing API (/api/v1) that checkouts and other systems call with an API key: issue, find and revoke licenses,
/// and read the product catalog.
/// </summary>
public static class LicenseApi
{
    /// <summary>
    /// The rate limiting policy applied to the API and the license check endpoint.
    /// </summary>
    public const string RateLimitPolicy = "api";

    /// <summary>
    /// Adds the API's services: settings, API key authentication, its authorization policies, rate limiting and
    /// trusted proxy headers.
    /// </summary>
    /// <param name="services">The app's services.</param>
    /// <param name="configuration">The app's configuration; settings are read from its "Api" section.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddLicenseApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ApiOptions>(configuration.GetSection("Api"));
        var options = configuration.GetSection("Api").Get<ApiOptions>() ?? new ApiOptions();

        services.AddSingleton<ApiKeyService>();
        services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyDefaults.Scheme, null);

        // Each policy names the API key scheme, so only a key (never the admin's cookie) can satisfy it.
        services.AddAuthorizationBuilder()
            .AddPolicy(ApiPolicies.Issue, p => ApiKeyPolicy(p, ApiScopes.IssueLicenses))
            .AddPolicy(ApiPolicies.Read, p => ApiKeyPolicy(p, ApiScopes.ReadLicenses))
            .AddPolicy(ApiPolicies.Revoke, p => ApiKeyPolicy(p, ApiScopes.RevokeLicenses))
            .AddPolicy(ApiPolicies.Catalog, p => ApiKeyPolicy(p, ApiScopes.ReadCatalog));

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(RateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = options.RateLimitPerMinute, Window = TimeSpan.FromMinutes(1) }));
        });

        var (proxies, networks) = ParseKnownProxies(options.KnownProxies);
        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.KnownProxies.Clear();
            o.KnownIPNetworks.Clear();
            proxies.ForEach(o.KnownProxies.Add);
            networks.ForEach(o.KnownIPNetworks.Add);
        });

        services.AddProblemDetails();
        return services;
    }

    private static (List<IPAddress> Proxies, List<IPNetwork> Networks) ParseKnownProxies(string[] values)
    {
        List<IPAddress> proxies = [];
        List<IPNetwork> networks = [];
        foreach (var value in values)
        {
            if (IPAddress.TryParse(value, out var address))
            {
                proxies.Add(address);
            }
            // A range of everything would let any visitor pose as another, or as this machine.
            else if (IPNetwork.TryParse(value, out var network) && network.PrefixLength > 0)
            {
                networks.Add(network);
            }
            else
            {
                throw new InvalidOperationException(
                    $"Api:KnownProxies has '{value}'. Use an IP address, or a range such as 172.18.0.0/16.");
            }
        }

        return (proxies, networks);
    }

    private static void ApiKeyPolicy(Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder p, ApiScopes scope) =>
        p.AddAuthenticationSchemes(ApiKeyDefaults.Scheme).RequireAuthenticatedUser().RequireClaim(ApiKeyDefaults.ScopeClaim, ApiKeyDefaults.ScopeName(scope));

    /// <summary>
    /// Maps the API's endpoints under /api/v1.
    /// </summary>
    /// <param name="endpoints">The app's endpoint routes.</param>
    /// <returns>The same endpoint route builder.</returns>
    public static IEndpointRouteBuilder MapLicenseApi(this IEndpointRouteBuilder endpoints)
    {
        // No cookies are accepted here, so there is nothing for cross-site request forgery to ride on.
        var api = endpoints.MapGroup("/api/v1").RequireRateLimiting(RateLimitPolicy).DisableAntiforgery().WithTags("Licenses");

        api.MapPost("/licenses", IssueAsync).RequireAuthorization(ApiPolicies.Issue)
            .WithSummary("Issue a license for a purchase")
            .WithDescription("Signs a new license key. Idempotent on externalReference: a retry returns the license already issued (200) instead of a new one (201).");
        api.MapGet("/licenses/{id:guid}", GetAsync).RequireAuthorization(ApiPolicies.Read).WithSummary("Get a license, including its key");
        api.MapGet("/licenses", FindAsync).RequireAuthorization(ApiPolicies.Read).WithSummary("Find licenses by externalReference or customer email");
        api.MapPost("/licenses/{id:guid}/revoke", RevokeAsync).RequireAuthorization(ApiPolicies.Revoke).WithSummary("Revoke a license, e.g. after a refund");
        api.MapGet("/products", ProductsAsync).RequireAuthorization(ApiPolicies.Catalog).WithTags("Catalog").WithSummary("Products, editions and features this key may use");
        return endpoints;
    }

    // ----- handlers -----

    private static async Task<IResult> IssueAsync(
        IssueLicenseApiRequest body, ClaimsPrincipal user, IDbContextFactory<AdminDbContext> dbFactory, LicenseIssuer issuer,
        TimeProvider time, ILoggerFactory loggers, SettingsStore settings)
    {
        var portal = (await settings.GetAsync<PortalSettings>()).Value;
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(body.Product))
        {
            errors["product"] = ["Give the product code, e.g. \"acme-ops\"."];
        }

        if (string.IsNullOrWhiteSpace(body.ExternalReference))
        {
            errors["externalReference"] = ["Give your id for this purchase, e.g. the order line id. It makes retries safe."];
        }
        else if (body.ExternalReference.Trim().Length > 200)
        {
            errors["externalReference"] = ["At most 200 characters."];
        }

        if (body.CustomerId is null && string.IsNullOrWhiteSpace(body.Customer?.Name) && string.IsNullOrWhiteSpace(body.Customer?.Email))
        {
            errors["customer"] = ["Give customer.name (and ideally customer.email), or customerId."];
        }

        if (body.ExpiresUtc is not null && body.ValidDays is not null)
        {
            errors["validDays"] = ["Use either expiresUtc or validDays, not both."];
        }

        if (body.ValidDays is < 1 or > 36500)
        {
            errors["validDays"] = ["Between 1 and 36500."];
        }

        if (body.CustomerRegistersMachine && !string.IsNullOrWhiteSpace(body.MachineId))
        {
            errors["customerRegistersMachine"] = ["Give machineId, or let the customer register the machine, not both."];
        }

        if (body.CustomerRegistersMachine && body.CustomerId is null && string.IsNullOrWhiteSpace(body.Customer?.Email))
        {
            errors["customer.email"] = ["The customer signs in to the portal with their email address, so give customer.email."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        var code = body.Product!.Trim().ToLowerInvariant();
        var product = await db.Products.AsNoTracking().Include(p => p.Editions).Include(p => p.Features).AsSplitQuery()
            .SingleOrDefaultAsync(p => p.Code == code);
        if (product is null || !user.CanUseProduct(product.Id))
        {
            return Problem(404, "Unknown product", $"No product with code '{code}' is available to this API key.");
        }

        var reference = body.ExternalReference!.Trim();
        if (await issuer.FindByReferenceAsync(reference) is { } existing)
        {
            return existing.ProductId == product.Id
                ? TypedResults.Ok(await LoadDtoAsync(portal, db, existing.Id))
                : Problem(409, "Reference already used", $"externalReference '{reference}' was already used for a license of another product.");
        }

        // Edition: by name or code; default to the only one offered.
        var offered = product.Editions.Where(e => !e.IsRetired).ToList();
        ProductEdition? edition;
        if (string.IsNullOrWhiteSpace(body.Edition))
        {
            if (offered.Count != 1)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["edition"] = [$"{product.Name} has several editions: {string.Join(", ", offered.Select(e => e.Name))}. Choose one."] });
            }

            edition = offered[0];
        }
        else
        {
            var wanted = body.Edition.Trim();
            edition = offered.FirstOrDefault(e => string.Equals(e.Name, wanted, StringComparison.OrdinalIgnoreCase))
                      ?? (byte.TryParse(wanted, out var c) ? offered.FirstOrDefault(e => e.Code == c) : null);
            if (edition is null)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["edition"] = [$"'{wanted}' isn't an edition of {product.Name}. Offered: {string.Join(", ", offered.Select(e => e.Name))}."] });
            }
        }

        // Optional explicit feature list.
        ulong? features = null;
        if (body.Features is { Length: > 0 })
        {
            var mask = 0UL;
            foreach (var key in body.Features)
            {
                var f = product.Features.FirstOrDefault(x => !x.IsRetired && string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
                if (f is null)
                {
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["features"] = [$"'{key}' isn't an offered feature of {product.Name}."] });
                }

                mask |= f.Mask;
            }
            features = mask;
        }

        // Customer: by id, else by email, else new.
        Customer? customer;
        if (body.CustomerId is { } cid)
        {
            customer = await db.Customers.FindAsync(cid);
            if (customer is null)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["customerId"] = [$"No customer {cid}."] });
            }
        }
        else
        {
            var email = string.IsNullOrWhiteSpace(body.Customer!.Email) ? null : body.Customer.Email.Trim();
            var name = string.IsNullOrWhiteSpace(body.Customer.Name) ? email! : body.Customer.Name.Trim();
            if (name.Length > 64)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["customer.name"] = ["At most 64 characters (it is written into the key)."] });
            }

            customer = email is null ? null
                : await db.Customers.Where(c => c.Email != null && c.Email.ToLower() == email.ToLower()).OrderBy(c => c.Id).FirstOrDefaultAsync();
            if (customer is null)
            {
                customer = new Customer { Name = name, Email = email, Notes = $"Created by the API ({user.Identity!.Name})." };
                db.Customers.Add(customer);
                await db.SaveChangesAsync();
            }
        }

        // A time sent with an offset ("+02:00") arrives as local time, so convert it. One without an offset is taken as UTC.
        DateTime? expires = body.ExpiresUtc is { } e2 ? (e2.Kind == DateTimeKind.Local ? e2.ToUniversalTime() : DateTime.SpecifyKind(e2, DateTimeKind.Utc))
            : body.ValidDays is { } days ? time.GetUtcNow().UtcDateTime.Date.AddDays(days + 1).AddSeconds(-1)
            : null;

        var request = new IssueLicenseRequest
        {
            ProductId = product.Id,
            CustomerId = customer.Id,
            EditionCode = edition.Code,
            CustomFeatures = features,
            MachineId = body.MachineId,
            CustomerRegistersMachine = body.CustomerRegistersMachine,
            OfflineOnly = body.OfflineOnly,
            ExpiresUtc = expires,
            Notes = body.Notes,
            ExternalReference = reference,
        };
        try
        {
            var (license, created) = await issuer.IssueOrGetAsync(request, user.Identity!.Name!);
            var dto = await LoadDtoAsync(portal, db, license.Id);
            if (!created)
            {
                return TypedResults.Ok(dto);
            }

            loggers.CreateLogger("EntitleForge.Admin.Api").LogInformation("{Client} issued {Product} license {Id} for {Reference}", user.Identity.Name, product.Code, license.Id, reference);
            return TypedResults.Created($"/api/v1/licenses/{license.Id}", dto);
        }
        catch (ArgumentException ex) { return Problem(400, "Invalid request", ex.Message); }
        catch (InvalidOperationException ex) { return Problem(409, "Can't issue", ex.Message); }
    }

    private static async Task<IResult> GetAsync(Guid id, ClaimsPrincipal user, IDbContextFactory<AdminDbContext> dbFactory, SettingsStore settings)
    {
        var portal = (await settings.GetAsync<PortalSettings>()).Value;
        await using var db = await dbFactory.CreateDbContextAsync();
        var dto = await LoadDtoAsync(portal, db, id);
        // A license of a product the key may not use is reported as missing, so its existence isn't revealed.
        return dto is not null && user.CanUseProduct(dto.Product.Id) ? TypedResults.Ok(dto) : Problem(404, "Not found", "No such license.");
    }

    private static async Task<IResult> FindAsync(
        [FromQuery] string? externalReference, [FromQuery] string? customerEmail, ClaimsPrincipal user, IDbContextFactory<AdminDbContext> dbFactory,
        SettingsStore settings)
    {
        var portal = (await settings.GetAsync<PortalSettings>()).Value;
        if (string.IsNullOrWhiteSpace(externalReference) && string.IsNullOrWhiteSpace(customerEmail))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["query"] = ["Give externalReference or customerEmail."] });
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        var q = db.Licenses.AsQueryable();
        // Filtered in the query, so licenses of other products don't use up the 100 results.
        if (user.AllowedProducts() is { } allowed)
        {
            q = q.Where(l => allowed.Contains(l.ProductId));
        }

        if (!string.IsNullOrWhiteSpace(externalReference))
        {
            q = q.Where(l => l.ExternalReference == externalReference.Trim());
        }

        if (!string.IsNullOrWhiteSpace(customerEmail))
        {
            var email = customerEmail.Trim().ToLower();
            q = q.Where(l => l.Customer.Email != null && l.Customer.Email.ToLower() == email);
        }
        var ids = await q.OrderByDescending(l => l.IssuedUtc).Select(l => l.Id).Take(100).ToListAsync();
        var result = new List<LicenseDto>();
        foreach (var id in ids)
        {
            result.Add((await LoadDtoAsync(portal, db, id))!);
        }

        return TypedResults.Ok(result);
    }

    private static async Task<IResult> RevokeAsync(Guid id, RevokeApiRequest? body, ClaimsPrincipal user, IDbContextFactory<AdminDbContext> dbFactory, LicenseIssuer issuer,
        SettingsStore settings)
    {
        var portal = (await settings.GetAsync<PortalSettings>()).Value;
        await using var db = await dbFactory.CreateDbContextAsync();
        var lic = await db.Licenses.AsNoTracking().SingleOrDefaultAsync(l => l.Id == id);
        if (lic is null || !user.CanUseProduct(lic.ProductId))
        {
            return Problem(404, "Not found", "No such license.");
        }

        await issuer.RevokeAsync(id, body?.Reason, user.Identity!.Name!);
        return TypedResults.Ok(await LoadDtoAsync(portal, db, id));
    }

    private static async Task<IResult> ProductsAsync(ClaimsPrincipal user, IDbContextFactory<AdminDbContext> dbFactory)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var products = await db.Products.AsNoTracking().Include(p => p.Editions).Include(p => p.Features).AsSplitQuery()
            .Where(p => !p.IsArchived).OrderBy(p => p.Name).ToListAsync();
        return TypedResults.Ok(products.Where(p => user.CanUseProduct(p.Id)).Select(p => new ProductDto(
            p.Id, p.Code, p.Name, p.Description,
            p.Editions.Where(e => !e.IsRetired).OrderBy(e => e.Code).Select(e => new CatalogEditionDto(e.Code, e.Name, e.IncludesAllFeatures, FeatureKeys(e.GetOfferedMask(p.Features), p.Features))).ToList(),
            p.Features.Where(f => !f.IsRetired).OrderBy(f => f.Bit).Select(f => new FeatureDto(f.Key, f.Name, f.Description)).ToList())).ToList());
    }

    // ----- helpers -----

    private static async Task<LicenseDto?> LoadDtoAsync(PortalSettings portal, AdminDbContext db, Guid id)
    {
        var l = await db.Licenses.AsNoTracking().Include(x => x.Customer)
            .Include(x => x.Product).ThenInclude(p => p.Editions)
            .Include(x => x.Product).ThenInclude(p => p.Features)
            .AsSplitQuery().SingleOrDefaultAsync(x => x.Id == id);
        if (l is null)
        {
            return null;
        }

        var edition = l.Product.Editions.FirstOrDefault(e => e.Code == l.EditionCode);
        return new LicenseDto(
            l.Id, l.AwaitingMachine ? null : l.Key, l.StateAt(DateTime.UtcNow).ToString(),
            new ProductRefDto(l.Product.Id, l.Product.Code, l.Product.Name),
            new EditionDto(l.EditionCode, edition?.Name ?? $"#{l.EditionCode}"),
            l.Features == LicenseData.AllFeatures, FeatureKeys(l.Features, l.Product.Features),
            new CustomerDto(l.Customer.Id, l.Customer.Name, l.Customer.Email), l.MachineId,
            l.CustomerRegistersMachine, l.AwaitingMachine,
            l.AwaitingMachine && portal.Enabled && !string.IsNullOrWhiteSpace(portal.PublicUrl) ? $"{portal.PublicUrl.TrimEnd('/')}/portal" : null,
            l.IssuedUtc, l.ExpiresUtc, l.RevokedUtc, l.RevokedReason, l.ExternalReference, l.IssuedBy, l.OfflineOnly);
    }

    private static List<string> FeatureKeys(ulong mask, IEnumerable<ProductFeature> features) =>
        features.Where(f => (mask & f.Mask) != 0).OrderBy(f => f.Bit).Select(f => f.Key).ToList();

    private static IResult Problem(int status, string title, string detail) => TypedResults.Problem(statusCode: status, title: title, detail: detail);
}
