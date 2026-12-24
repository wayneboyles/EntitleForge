namespace EntitleForge.Hosting;

/// <summary>
/// The result of <see cref="LicenseService.CheckOnlineAsync"/>.
/// </summary>
public enum LicenseCheckOutcome
{
    /// <summary>
    /// Online checks are off for this product, or there is no license to check.
    /// </summary>
    NotNeeded,

    /// <summary>
    /// The server confirmed the license.
    /// </summary>
    Confirmed,

    /// <summary>
    /// The server said the license was revoked, replaced or unknown. The license stops working.
    /// </summary>
    Rejected,

    /// <summary>
    /// The server could not be reached, or its answer could not be verified. The grace period applies.
    /// </summary>
    Failed,
}
