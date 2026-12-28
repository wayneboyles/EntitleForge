using EntitleForge.Admin.Data;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;

namespace EntitleForge.Admin.Identity;

/// <summary>
/// Sets up staff sign-in: local accounts (ASP.NET Core Identity), the sign-in cookie, roles and policies.
/// </summary>
public static class IdentitySetup
{
    /// <summary>
    /// How often a signed-in user's account is re-checked, so a disabled user or changed role takes effect quickly.
    /// </summary>
    public static readonly TimeSpan RevalidationInterval = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Adds Identity with the admin's password and lockout rules, the sign-in cookie, the authorization policies
    /// (<see cref="Policies"/>), <see cref="CurrentUser"/> and <see cref="UserAdminService"/>.
    /// </summary>
    /// <param name="services">The app's services.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddAdminIdentity(this IServiceCollection services)
    {
        services.AddCascadingAuthenticationState();
        services.AddScoped<AuthenticationStateProvider, RevalidatingIdentityAuthenticationStateProvider>();

        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();

        services.AddIdentityCore<AdminUser>(o =>
            {
                // Long passwords beat complexity rules (NIST SP 800-63B); length is the only requirement.
                o.Password.RequiredLength = 12;
                o.Password.RequireDigit = false;
                o.Password.RequireLowercase = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Password.RequiredUniqueChars = 4;

                o.Lockout.AllowedForNewUsers = true;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                o.User.RequireUniqueEmail = false;
                o.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@";
                o.SignIn.RequireConfirmedAccount = false;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AdminDbContext>()
            .AddUserStore<AdminUserStore>()
            .AddClaimsPrincipalFactory<AdminClaimsFactory>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = RevalidationInterval);

        services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = ".EntitleForge.Auth";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            o.ExpireTimeSpan = TimeSpan.FromHours(8);
            o.SlidingExpiration = true;
            o.LoginPath = "/Account/Login";
            o.LogoutPath = "/Account/Logout";
            o.AccessDeniedPath = "/Account/AccessDenied";
        });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.ManageUsers, p => p.RequireRole(Roles.Administrator))
            .AddPolicy(Policies.ManageCatalog, p => p.RequireRole(Roles.Administrator))
            .AddPolicy(Policies.IssueLicenses, p => p.RequireRole(Roles.Administrator, Roles.Issuer))
            .AddPolicy(Policies.ViewLicenseKeys, p => p.RequireRole(Roles.Administrator, Roles.Issuer))
            .AddPolicy(Policies.ManageApiKeys, p => p.RequireRole(Roles.Administrator))
            .AddPolicy(Policies.ManageSettings, p => p.RequireRole(Roles.Administrator));

        services.AddScoped<CurrentUser>();
        services.AddScoped<UserAdminService>();
        
        return services;
    }

    /// <summary>
    /// Maps the account endpoints that need a real HTTP response to set or clear the cookie (sign-out).
    /// </summary>
    /// <param name="endpoints">The app's endpoint routes.</param>
    /// <returns>The same endpoint route builder.</returns>
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/Account/Logout", async Task<IResult> (SignInManager<AdminUser> signIn, IAntiforgery antiforgery, ILogger<SignInManager<AdminUser>> logger, HttpContext http) =>
        {
            // The antiforgery middleware only records the result; an endpoint without form binding must enforce it.
            if (!await antiforgery.IsRequestValidAsync(http))
            {
                return TypedResults.Problem(statusCode: 400, title: "Invalid request", detail: "The sign-out form was not valid. Reload the page and try again.");
            }

            var name = http.User.Identity?.Name;
            await signIn.SignOutAsync();
            logger.LogInformation("{User} signed out", name);
            return TypedResults.LocalRedirect("~/Account/Login");
        })
        .RequireAuthorization()
        .DisableAntiforgery() // validated explicitly above
        .ExcludeFromDescription();
        
        return endpoints;
    }
}
