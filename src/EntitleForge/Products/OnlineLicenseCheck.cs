using EntitleForge.Validation;

namespace EntitleForge.Products;

/// <summary>
/// How an app confirms its license online. Set in EntitleForge.Admin (product Overview tab) and generated into ProductLicense.cs.
/// </summary>
public sealed class OnlineLicenseCheck
{
    /// <summary>
    /// The EntitleForge.Admin address apps can reach, such as https://licensing.example.com/.
    /// </summary>
    public required Uri ServerUrl { get; init; }

    /// <summary>
    /// How often the app confirms its license.
    /// </summary>
    public TimeSpan Interval { get; init; } = TimeSpan.FromDays(1);

    /// <summary>
    /// How long the app keeps working when the server can't be reached (offline, firewall, server down). After that the
    /// license shows <see cref="LicenseStatus.CheckOverdue"/> until a check succeeds. A revoked license stops at the next successful check.
    /// </summary>
    public TimeSpan GracePeriod { get; init; } = TimeSpan.FromDays(14);
}
