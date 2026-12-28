using System.Security.Claims;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace EntitleForge.Admin.Identity;

/// <summary>
/// Adds the display name to a signed-in user's claims, so the user menu can show it without asking the database.
/// </summary>
/// <param name="users">The accounts.</param>
/// <param name="roles">The roles.</param>
/// <param name="options">Identity settings.</param>
public sealed class AdminClaimsFactory(UserManager<AdminUser> users, RoleManager<IdentityRole> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<AdminUser, IdentityRole>(users, roles, options)
{
    /// <summary>
    /// The claim with the display name. Missing when the user has none.
    /// </summary>
    public const string DisplayName = "entitleforge:display_name";

    /// <summary>
    /// Creates the user's claims.
    /// </summary>
    /// <param name="user">The account.</param>
    /// <returns>Identity's own claims and the display name.</returns>
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AdminUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (!string.IsNullOrWhiteSpace(user.DisplayName))
        {
            identity.AddClaim(new Claim(DisplayName, user.DisplayName));
        }

        return identity;
    }
}
