namespace EntitleForge.Keys;

/// <summary>
/// Options signed into a license key.
/// </summary>
[Flags]
public enum LicenseFlags : byte
{
    /// <summary>
    /// No options.
    /// </summary>
    None = 0,

    /// <summary>
    /// The license is never checked online, even when the product has the online license check on. For customers
    /// without internet access (air-gapped sites). Revoking it has no effect on installations that have it.
    /// </summary>
    OfflineOnly = 1 << 0,
}
