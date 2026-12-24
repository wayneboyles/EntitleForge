using EntitleForge.Keys;

namespace EntitleForge.Products;

/// <summary>
/// Feature checks on <see cref="LicenseData"/> that take the product's Feature enum instead of raw bits.
/// </summary>
public static class LicenseDataFeatureExtensions
{
    /// <summary>
    /// Checks whether the license includes every flag in <paramref name="feature"/>.
    /// </summary>
    /// <typeparam name="TFeature">The product's Feature enum.</typeparam>
    /// <param name="license">The license to check.</param>
    /// <param name="feature">The feature, or several combined.</param>
    /// <returns>True when all of the flags are licensed.</returns>
    public static bool HasFeature<TFeature>(this LicenseData license, TFeature feature) where TFeature : struct, Enum =>
        license.HasAllFeatures(FeatureMask.Of(feature));

    /// <summary>
    /// Checks whether the license includes at least one flag in <paramref name="feature"/>.
    /// </summary>
    /// <typeparam name="TFeature">The product's Feature enum.</typeparam>
    /// <param name="license">The license to check.</param>
    /// <param name="feature">The feature, or several combined.</param>
    /// <returns>True when any of the flags is licensed.</returns>
    public static bool HasAnyFeature<TFeature>(this LicenseData license, TFeature feature) where TFeature : struct, Enum =>
        license.HasAnyFeature(FeatureMask.Of(feature));
}
