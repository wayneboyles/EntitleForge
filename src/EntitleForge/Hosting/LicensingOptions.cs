using EntitleForge.Products;

namespace EntitleForge.Hosting;

/// <summary>
/// Licensing settings, from the "Licensing" section of the app's configuration.
/// </summary>
public sealed class LicensingOptions
{
    /// <summary>
    /// The configuration section the settings are read from.
    /// </summary>
    public const string Section = "Licensing";

    /// <summary>
    /// Folder for the encrypted license file. Leave empty for the platform default, where {code} is the product code
    /// (<see cref="LicensedProduct.Code"/>, e.g. "acme-ops"):
    /// Windows: %ProgramData%\{code}
    /// Linux:   $STATE_DIRECTORY (systemd StateDirectory=), else /var/lib/{code} when run as root,
    ///          else $XDG_DATA_HOME/{code}, which defaults to ~/.local/share/{code}
    /// </summary>
    public string? StoragePath { get; set; }

    /// <summary>
    /// How often the license is re-checked (for example, so an expiry takes effect without a restart).
    /// </summary>
    public TimeSpan RevalidateInterval { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    /// How far back the clock may move before an expiring license is treated as tampered.
    /// </summary>
    public TimeSpan ClockSkewTolerance { get; set; } = TimeSpan.FromHours(36);

    /// <summary>
    /// How pages whose feature is not licensed are shown.
    /// </summary>
    public LockedPageMode LockedPageMode { get; set; } = LockedPageMode.NotFound;
}
