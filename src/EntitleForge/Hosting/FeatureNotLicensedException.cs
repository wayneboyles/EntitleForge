namespace EntitleForge.Hosting;

/// <summary>
/// Thrown by <see cref="LicenseService.EnsureEnabled(ulong)"/> when a feature is used without a license that includes it.
/// </summary>
/// <param name="feature">The feature's bits.</param>
/// <param name="featureName">The feature's display name, for the message.</param>
public sealed class FeatureNotLicensedException(ulong feature, string featureName)
    : InvalidOperationException($"The '{featureName}' feature is not licensed.")
{
    /// <summary>
    /// The feature's bits. Cast to the product's Feature enum to compare.
    /// </summary>
    public ulong Feature { get; } = feature;
}
