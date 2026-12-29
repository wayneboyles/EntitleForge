namespace EntitleForge.Admin.Data;

/// <summary>
/// The groups of licenses that lists can be filtered by. The names are used in page addresses.
/// </summary>
public enum LicenseFilter
{
    /// <summary>
    /// Neither revoked nor expired. Includes those in <see cref="Expiring"/> and <see cref="Awaiting"/>.
    /// </summary>
    Active,

    /// <summary>
    /// Active, and expiring within <see cref="QueryExtensions.ExpiringSoonDays"/> days.
    /// </summary>
    Expiring,

    /// <summary>
    /// Active, but without a key until the customer registers a machine.
    /// </summary>
    Awaiting,

    /// <summary>
    /// Past the expiry date, and not revoked.
    /// </summary>
    Expired,

    /// <summary>
    /// Revoked by staff or through the API.
    /// </summary>
    Revoked,
}
