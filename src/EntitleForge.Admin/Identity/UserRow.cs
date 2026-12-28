namespace EntitleForge.Admin.Identity;

/// <summary>
/// A user account as listed on the Users page.
/// </summary>
/// <param name="Id">The user id.</param>
/// <param name="UserName">The user name.</param>
/// <param name="DisplayName">The optional friendly name.</param>
/// <param name="Email">The optional email address.</param>
/// <param name="Role">The user's role, or "(none)".</param>
/// <param name="IsDisabled">True when the account is disabled.</param>
/// <param name="LockedOutUntil">When a temporary lockout (after wrong passwords) ends, or null.</param>
/// <param name="TwoFactorEnabled">True when signing in also takes a code from an app.</param>
/// <param name="LastSignInUtc">When the user last signed in, or null.</param>
/// <param name="CreatedUtc">When the account was created.</param>
public sealed record UserRow(
    string Id, string UserName, string? DisplayName, string? Email, string Role,
    bool IsDisabled, DateTimeOffset? LockedOutUntil, bool TwoFactorEnabled, DateTime? LastSignInUtc, DateTime CreatedUtc);
