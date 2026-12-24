namespace EntitleForge.Admin.Services;

/// <summary>
/// What to issue: the input of <see cref="LicenseIssuer.IssueAsync"/>.
/// </summary>
public sealed class IssueLicenseRequest
{
    /// <summary>
    /// The product to issue a license for.
    /// </summary>
    public ushort ProductId { get; set; }

    /// <summary>
    /// The customer to issue it to.
    /// </summary>
    public int CustomerId { get; set; }

    /// <summary>
    /// The edition's code.
    /// </summary>
    public byte EditionCode { get; set; }

    /// <summary>
    /// Overrides the edition's features (a custom bundle). Null means use the edition's.
    /// </summary>
    public ulong? CustomFeatures { get; set; }

    /// <summary>
    /// Machine id from the customer's License page. Leave empty for a key that works on any machine.
    /// </summary>
    public string? MachineId { get; set; }

    /// <summary>
    /// No key yet: the customer registers their machine in the customer portal, which then signs a key for it.
    /// For purchases where the Machine ID isn't known, instead of a key that works on any machine.
    /// </summary>
    public bool CustomerRegistersMachine { get; set; }

    /// <summary>
    /// When the license expires (UTC), or null for never.
    /// </summary>
    public DateTime? ExpiresUtc { get; set; }

    /// <summary>
    /// Never checked online, even when the product has the online license check on (for customers without internet access).
    /// </summary>
    public bool OfflineOnly { get; set; }

    /// <summary>
    /// Optional notes for staff.
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// The caller's purchase id. When a license with this reference exists, <see cref="LicenseIssuer.IssueOrGetAsync"/> returns it.
    /// </summary>
    public string? ExternalReference { get; set; }
}
