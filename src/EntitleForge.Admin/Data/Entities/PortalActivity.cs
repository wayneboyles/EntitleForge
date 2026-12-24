using System.ComponentModel.DataAnnotations;

namespace EntitleForge.Admin.Data.Entities;

/// <summary>
/// Something a customer did in the portal. Only addresses that have licenses are recorded: requests for other
/// addresses are not, so the log can't become a list of who tried which address.
/// </summary>
public class PortalActivity
{
    /// <summary>
    /// The row id.
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// When it happened (UTC).
    /// </summary>
    public DateTime TimeUtc { get; set; }

    /// <summary>
    /// What happened.
    /// </summary>
    public PortalActivityKind Kind { get; set; }

    /// <summary>
    /// Normalized (lower-case) address.
    /// </summary>
    [Required, MaxLength(200)]
    public string Email { get; set; } = "";

    /// <summary>
    /// The license concerned, if any.
    /// </summary>
    public Guid? LicenseId { get; set; }

    /// <summary>
    /// The address the request came from.
    /// </summary>
    [MaxLength(64)]
    public string? IpAddress { get; set; }

    /// <summary>
    /// The browser's User-Agent header.
    /// </summary>
    [MaxLength(300)]
    public string? UserAgent { get; set; }

    /// <summary>
    /// Optional details, such as which attempt a wrong code was.
    /// </summary>
    [MaxLength(500)]
    public string? Detail { get; set; }
}
