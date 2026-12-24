namespace EntitleForge.Admin.Data.Entities;

/// <summary>
/// Where an issued license stands at a given time (<see cref="IssuedLicense.StateAt"/>).
/// </summary>
public enum IssuedLicenseState
{
    /// <summary>
    /// Neither revoked nor expired.
    /// </summary>
    Active,

    /// <summary>
    /// Past its expiry date.
    /// </summary>
    Expired,

    /// <summary>
    /// Revoked by staff or through the API.
    /// </summary>
    Revoked,
}
