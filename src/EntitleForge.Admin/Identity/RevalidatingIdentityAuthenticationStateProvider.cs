using System.Security.Claims;

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace EntitleForge.Admin.Identity;

/// <summary>
/// A Blazor Server circuit keeps the user it started with. This re-checks the account's security stamp every
/// <see cref="IdentitySetup.RevalidationInterval"/>, and signs the circuit out when the password, role or
/// enabled state changed, or the account was deleted.
/// </summary>
/// <param name="loggerFactory">Creates the provider's logger.</param>
/// <param name="scopeFactory">Creates a scope for each check, so it gets a fresh UserManager.</param>
/// <param name="options">Identity settings, for the security stamp claim type.</param>
internal sealed class RevalidatingIdentityAuthenticationStateProvider(
    ILoggerFactory loggerFactory,
    IServiceScopeFactory scopeFactory,
    IOptions<IdentityOptions> options)
    : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    /// <summary>
    /// How often the account is re-checked.
    /// </summary>
    protected override TimeSpan RevalidationInterval => IdentitySetup.RevalidationInterval;

    /// <summary>
    /// Checks that the account still exists, is enabled and not locked out, and has the security stamp the circuit started with.
    /// </summary>
    /// <param name="authenticationState">The circuit's current user.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>True to keep the circuit signed in.</returns>
    protected override async Task<bool> ValidateAuthenticationStateAsync(AuthenticationState authenticationState, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AdminUser>>();
        var principal = authenticationState.User;

        var user = await users.GetUserAsync(principal);
        if (user is null || user.IsDisabled || await users.IsLockedOutAsync(user))
        {
            return false;
        }

        if (!users.SupportsUserSecurityStamp)
        {
            return true;
        }

        var stampInCookie = principal.FindFirstValue(options.Value.ClaimsIdentity.SecurityStampClaimType);
        return stampInCookie == await users.GetSecurityStampAsync(user);
    }
}
