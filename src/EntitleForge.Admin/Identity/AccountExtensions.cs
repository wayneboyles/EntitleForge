using Microsoft.AspNetCore.Identity;

namespace EntitleForge.Admin.Identity;

/// <summary>
/// Account changes that several pages and services share.
/// </summary>
internal static class AccountExtensions
{
    /// <summary>
    /// Records that the user has just signed in.
    /// </summary>
    /// <param name="users">The accounts.</param>
    /// <param name="user">The account.</param>
    /// <returns>A task that completes when it is saved.</returns>
    public static Task RecordSignInAsync(this UserManager<AdminUser> users, AdminUser user)
    {
        user.LastSignInUtc = DateTime.UtcNow;
        return users.UpdateAsync(user);
    }

    /// <summary>
    /// Turns off two-factor authentication and forgets the authenticator key and recovery codes. Signs out open sessions.
    /// Doesn't use the key ring, so <see cref="ConsoleRecovery"/> can call it from another Windows account.
    /// </summary>
    /// <param name="users">The accounts.</param>
    /// <param name="user">The account.</param>
    /// <returns>A task that completes when the password alone is enough to sign in.</returns>
    public static async Task TurnOffTwoFactorAsync(this UserManager<AdminUser> users, AdminUser user)
    {
        (await users.SetTwoFactorEnabledAsync(user, false)).ThrowIfFailed();
        (await users.RemoveAuthenticationTokenAsync(user, AdminUserStore.Provider, AdminUserStore.AuthenticatorKey)).ThrowIfFailed();
        (await users.RemoveAuthenticationTokenAsync(user, AdminUserStore.Provider, AdminUserStore.RecoveryCodes)).ThrowIfFailed();
    }

    /// <summary>
    /// Throws when Identity refused a change.
    /// </summary>
    /// <param name="result">Identity's answer.</param>
    /// <exception cref="ArgumentException">The change was refused. The message says why.</exception>
    public static void ThrowIfFailed(this IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new ArgumentException(result.Describe());
        }
    }

    /// <summary>
    /// Puts the reasons a change was refused in one text.
    /// </summary>
    /// <param name="result">Identity's answer.</param>
    /// <returns>The reasons.</returns>
    public static string Describe(this IdentityResult result) => string.Join(" ", result.Errors.Select(e => e.Description));
}
