using System.ComponentModel.DataAnnotations;

using Microsoft.AspNetCore.Identity;

namespace EntitleForge.Admin.Identity;

/// <summary>
/// A local account that can sign in to EntitleForge Admin.
/// </summary>
public class AdminUser : IdentityUser
{
    /// <summary>
    /// An optional friendly name, shown instead of the user name.
    /// </summary>
    [MaxLength(100)]
    public string? DisplayName { get; set; }

    /// <summary>
    /// When the account was created (UTC).
    /// </summary>
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When the user last signed in (UTC), or null.
    /// </summary>
    public DateTime? LastSignInUtc { get; set; }

    /// <summary>
    /// Disabled accounts can't sign in. Implemented as a permanent lockout, so Identity enforces it.
    /// </summary>
    public bool IsDisabled => LockoutEnd is { } end && end >= DateTimeOffset.MaxValue.AddYears(-1);

    /// <summary>
    /// The name to show: the display name, else the user name.
    /// </summary>
    public string Label => string.IsNullOrWhiteSpace(DisplayName) ? UserName ?? Id : DisplayName;
}
