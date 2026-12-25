using System.ComponentModel.DataAnnotations;

namespace EntitleForge.Admin.Data.Entities;

/// <summary>
/// A record of every key issued. The key text is stored so it can be sent again.
/// </summary>
public class IssuedLicense
{
    /// <summary>
    /// The license id, also signed into the key.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The product the license is for.
    /// </summary>
    public ushort ProductId { get; set; }

    /// <summary>
    /// The product the license is for.
    /// </summary>
    public Product Product { get; set; } = null!;

    /// <summary>
    /// The customer the license was issued to.
    /// </summary>
    public int CustomerId { get; set; }

    /// <summary>
    /// The customer the license was issued to.
    /// </summary>
    public Customer Customer { get; set; } = null!;

    /// <summary>
    /// The id of the product signing key that signed the current key.
    /// </summary>
    public byte SigningKeyId { get; set; }

    /// <summary>
    /// The edition code written into the key.
    /// </summary>
    public byte EditionCode { get; set; }

    /// <summary>
    /// The feature mask written into the key.
    /// </summary>
    public ulong Features { get; set; }

    /// <summary>
    /// Formatted machine id, or null for a key that works on any machine (or one still waiting for its machine).
    /// </summary>
    [MaxLength(32)]
    public string? MachineId { get; set; }

    /// <summary>
    /// The customer registers the machine in the customer portal, e.g. when the license was bought at a checkout that
    /// doesn't know the Machine ID. Until they do, <see cref="MachineId"/> is null and there is no key yet.
    /// </summary>
    public bool CustomerRegistersMachine { get; set; }

    /// <summary>
    /// How many times the customer moved the license to another machine after registering the first one.
    /// </summary>
    public int MachineChanges { get; set; }

    /// <summary>
    /// When the current machine was registered (UTC).
    /// </summary>
    public DateTime? MachineRegisteredUtc { get; set; }

    /// <summary>
    /// Who registered the current machine: the customer's email, or a staff user name.
    /// </summary>
    [MaxLength(256)]
    public string? MachineRegisteredBy { get; set; }

    /// <summary>
    /// When the license was issued (UTC).
    /// </summary>
    public DateTime IssuedUtc { get; set; }

    /// <summary>
    /// When the license expires (UTC), or null for never.
    /// </summary>
    public DateTime? ExpiresUtc { get; set; }

    /// <summary>
    /// The license key text. Empty while the license waits for the customer to register a machine.
    /// </summary>
    [Required]
    public string Key { get; set; } = "";

    /// <summary>
    /// The caller's own id for the purchase (e.g. "order-1042-line-1"), set by the API. Unique: a checkout that retries
    /// with the same reference gets the license it already received instead of a second one.
    /// </summary>
    [MaxLength(200)]
    public string? ExternalReference { get; set; }

    /// <summary>
    /// User name of the account that issued it, or "api:&lt;client&gt;" for the API. Null for licenses issued before sign-in existed.
    /// </summary>
    [MaxLength(256)]
    public string? IssuedBy { get; set; }

    /// <summary>
    /// When the license was revoked (UTC), or null.
    /// </summary>
    public DateTime? RevokedUtc { get; set; }

    /// <summary>
    /// Why the license was revoked.
    /// </summary>
    [MaxLength(500)]
    public string? RevokedReason { get; set; }

    /// <summary>
    /// Who revoked the license.
    /// </summary>
    [MaxLength(256)]
    public string? RevokedBy { get; set; }

    /// <summary>
    /// Optional notes for staff.
    /// </summary>
    [MaxLength(2000)]
    public string? Notes { get; set; }

    /// <summary>
    /// Never checked online, even when the product has the online license check on (air-gapped customers). Signed into the key
    /// (<see cref="LicenseFlags.OfflineOnly"/>), so it can't be changed without issuing a new key.
    /// Revoking an offline-only license has no effect where it is installed.
    /// </summary>
    public bool OfflineOnly { get; set; }

    /// <summary>
    /// Online checks: when an installation last asked the server about this license.
    /// </summary>
    public DateTime? LastCheckUtc { get; set; }

    /// <summary>
    /// Online checks: the address the last check came from.
    /// </summary>
    [MaxLength(64)]
    public string? LastCheckIp { get; set; }

    /// <summary>
    /// Online checks: the Machine ID of the installation that last checked.
    /// </summary>
    [MaxLength(32)]
    public string? LastCheckMachineId { get; set; }

    /// <summary>
    /// Online checks: what the server last answered (Valid, Revoked, Replaced, or Unknown while there is no key yet).
    /// </summary>
    [MaxLength(20)]
    public string? LastCheckVerdict { get; set; }

    /// <summary>
    /// Online checks: how many checks have been answered for this license.
    /// </summary>
    public int CheckCount { get; set; }

    /// <summary>
    /// Waiting for the customer to register a machine: there is no key yet.
    /// </summary>
    public bool AwaitingMachine => CustomerRegistersMachine && MachineId is null;

    /// <summary>
    /// Gets where the license stands at a given time.
    /// </summary>
    /// <param name="utcNow">The time to evaluate at (UTC).</param>
    /// <returns>Revoked, Expired or Active.</returns>
    public IssuedLicenseState StateAt(DateTime utcNow) =>
        RevokedUtc is not null ? IssuedLicenseState.Revoked
        : ExpiresUtc is { } e && utcNow >= e ? IssuedLicenseState.Expired
        : IssuedLicenseState.Active;
}
