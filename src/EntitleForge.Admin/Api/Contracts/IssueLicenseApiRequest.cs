namespace EntitleForge.Admin.Api.Contracts;

/// <summary>
/// The body of POST /api/v1/licenses: a license to issue for a purchase.
/// </summary>
public sealed class IssueLicenseApiRequest
{
    /// <summary>
    /// Product code, e.g. "acme-ops". Required.
    /// </summary>
    public string? Product { get; set; }

    /// <summary>
    /// Edition name ("Pro") or code ("2"). Optional when the product offers one edition.
    /// </summary>
    public string? Edition { get; set; }

    /// <summary>
    /// Optional feature keys to issue instead of the edition's features (add-ons, custom bundles).
    /// </summary>
    public string[]? Features { get; set; }

    /// <summary>
    /// The buyer. Matched to an existing customer by email; created otherwise.
    /// </summary>
    public ApiCustomer? Customer { get; set; }

    /// <summary>
    /// An existing customer id, instead of <see cref="Customer"/>.
    /// </summary>
    public int? CustomerId { get; set; }

    /// <summary>
    /// Machine ID from the product's License page. Omit for a key that works on any machine.
    /// </summary>
    public string? MachineId { get; set; }

    /// <summary>
    /// True: the license is for one machine, which the buyer registers in the customer portal. No key is returned
    /// yet (<c>key</c> is null, <c>awaitingMachine</c> true): send the buyer to <c>portalUrl</c>. Not with machineId.
    /// </summary>
    public bool CustomerRegistersMachine { get; set; }

    /// <summary>
    /// True: the license is never checked online, even when the product has the online license check on
    /// (for a buyer without internet access). Revoking it then has no effect where it is installed.
    /// </summary>
    public bool OfflineOnly { get; set; }

    /// <summary>
    /// Exact expiry (UTC). Or use <see cref="ValidDays"/>. Omit both for a perpetual license.
    /// </summary>
    public DateTime? ExpiresUtc { get; set; }

    /// <summary>
    /// Expires at the end of the day (UTC) this many days from now.
    /// </summary>
    public int? ValidDays { get; set; }

    /// <summary>
    /// Your id for the purchase, e.g. "order-1042-line-1". Required: retries with the same value return the same license.
    /// </summary>
    public string? ExternalReference { get; set; }

    /// <summary>
    /// Optional notes stored with the license, for staff.
    /// </summary>
    public string? Notes { get; set; }
}
