using System.Security.Claims;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;

namespace EntitleForge.Admin.Identity;

/// <summary>
/// The signed-in user, for components. Pages are already protected by [Authorize] and buttons hidden by
/// &lt;AuthorizeView&gt;; actions that change data also call <see cref="RequireAsync"/> so the check
/// lives next to the change and holds even if markup is reorganized later.
/// </summary>
/// <param name="authState">Provides the circuit's signed-in user.</param>
/// <param name="authorization">Evaluates policies.</param>
public sealed class CurrentUser(AuthenticationStateProvider authState, IAuthorizationService authorization)
{
    /// <summary>
    /// Gets the signed-in user. Asks the provider every time rather than caching, so it is never stale.
    /// </summary>
    /// <returns>The user's principal (unauthenticated when nobody is signed in).</returns>
#pragma warning disable BL0013
    public async Task<ClaimsPrincipal> GetPrincipalAsync() => (await authState.GetAuthenticationStateAsync()).User;
#pragma warning restore BL0013

    /// <summary>
    /// Gets the signed-in user's name.
    /// </summary>
    /// <returns>The user name, or "unknown".</returns>
    public async Task<string> GetNameAsync() => (await GetPrincipalAsync()).Identity?.Name ?? "unknown";

    /// <summary>
    /// Gets the signed-in user's id.
    /// </summary>
    /// <returns>The user id, or null when nobody is signed in.</returns>
    public async Task<string?> GetIdAsync() => (await GetPrincipalAsync()).FindFirstValue(ClaimTypes.NameIdentifier);

    /// <summary>
    /// Checks whether the signed-in user meets a policy.
    /// </summary>
    /// <param name="policy">One of <see cref="Policies"/>.</param>
    /// <returns>True when the user meets it.</returns>
    public async Task<bool> CanAsync(string policy) =>
        (await authorization.AuthorizeAsync(await GetPrincipalAsync(), policy)).Succeeded;

    /// <summary>
    /// Throws <see cref="UnauthorizedAccessException"/> unless the user meets the policy.
    /// </summary>
    /// <param name="policy">One of <see cref="Policies"/>.</param>
    /// <returns>The user name, for auditing.</returns>
    /// <exception cref="UnauthorizedAccessException">The user is not signed in or does not meet the policy.</exception>
    public async Task<string> RequireAsync(string policy)
    {
        var user = await GetPrincipalAsync();
        if (user.Identity?.IsAuthenticated != true || !(await authorization.AuthorizeAsync(user, policy)).Succeeded)
        {
            throw new UnauthorizedAccessException("You don't have permission to do that.");
        }

        return user.Identity.Name ?? "unknown";
    }
}
