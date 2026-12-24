using System.ComponentModel.DataAnnotations;

namespace EntitleForge.Admin.Data.Entities;

/// <summary>
/// A one-time code (and matching sign-in link) emailed to a customer for the portal. Only hashes are stored.
/// Rows are deleted a day after they expire.
/// </summary>
public class PortalSignInCode
{
    /// <summary>
    /// The row id.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// The address it was sent to, lower-cased.
    /// </summary>
    [Required, MaxLength(200)]
    public string Email { get; set; } = "";

    /// <summary>
    /// SHA-256 of <see cref="Salt"/> + the 6-digit code.
    /// </summary>
    [Required, MaxLength(64)]
    public string CodeHash { get; set; } = "";

    /// <summary>
    /// Random salt for <see cref="CodeHash"/>, as hex.
    /// </summary>
    [Required, MaxLength(32)]
    public string Salt { get; set; } = "";

    /// <summary>
    /// SHA-256 of the token in the emailed link.
    /// </summary>
    [Required, MaxLength(64)]
    public string LinkTokenHash { get; set; } = "";

    /// <summary>
    /// When the code was sent (UTC).
    /// </summary>
    public DateTime CreatedUtc { get; set; }

    /// <summary>
    /// When the code stops working (UTC).
    /// </summary>
    public DateTime ExpiresUtc { get; set; }

    /// <summary>
    /// Codes typed so far, right or wrong.
    /// </summary>
    public int Attempts { get; set; }

    /// <summary>
    /// When the code or link was used to sign in (UTC), or null.
    /// </summary>
    public DateTime? UsedUtc { get; set; }

    /// <summary>
    /// The address the code was requested from.
    /// </summary>
    [MaxLength(64)]
    public string? RequestedFrom { get; set; }
}
