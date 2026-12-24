namespace EntitleForge.Products;

/// <summary>
/// A feature the product offers, with its display name. <see cref="Feature"/> is a value of the product's own Feature enum.
/// </summary>
/// <param name="Feature">A value of the product's Feature enum.</param>
/// <param name="Name">The name shown to users, such as "Data Export".</param>
/// <param name="Description">An optional longer description.</param>
public sealed record LicensedFeature(Enum Feature, string Name, string Description = "")
{
    /// <summary>
    /// The feature's bits in a license key's feature mask.
    /// </summary>
    public ulong Mask { get; } = FeatureMask.Of(Feature);
}
