namespace EntitleForge.Products;

/// <summary>
/// Turns a value of a product's Feature enum into the bit mask stored in license keys.
/// </summary>
public static class FeatureMask
{
    /// <summary>
    /// Gets the bit mask of a Feature enum value.
    /// </summary>
    /// <param name="feature">A value of the product's Feature enum; several flags may be combined.</param>
    /// <returns>The feature bits.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="feature"/> is null. It must not count as "no feature", which needs no license.</exception>
    public static ulong Of(Enum feature)
    {
        ArgumentNullException.ThrowIfNull(feature);
        return Convert.ToUInt64(feature);
    }

    /// <summary>
    /// Gets the bit mask of a Feature enum value.
    /// </summary>
    /// <typeparam name="TFeature">The product's Feature enum.</typeparam>
    /// <param name="feature">A value of the product's Feature enum; several flags may be combined.</param>
    /// <returns>The feature bits.</returns>
    public static ulong Of<TFeature>(TFeature feature) where TFeature : struct, Enum => Convert.ToUInt64(feature);
}
