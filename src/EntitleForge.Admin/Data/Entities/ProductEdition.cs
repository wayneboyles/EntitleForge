using System.ComponentModel.DataAnnotations;

using EntitleForge.Keys;

namespace EntitleForge.Admin.Data.Entities;

/// <summary>
/// A named bundle of features (a tier), e.g. Standard or Pro.
/// </summary>
public class ProductEdition
{
    /// <summary>
    /// The product the edition belongs to.
    /// </summary>
    public ushort ProductId { get; set; }

    /// <summary>
    /// The product the edition belongs to.
    /// </summary>
    public Product Product { get; set; } = null!;

    /// <summary>
    /// 1-255, written into the key.
    /// </summary>
    public byte Code { get; set; }

    /// <summary>
    /// The edition's display name.
    /// </summary>
    [Required, MaxLength(50)]
    public string Name { get; set; } = "";

    /// <summary>
    /// When true the edition carries every bit, including features added to the product later
    /// (an "unlock everything" edition). Otherwise <see cref="FeatureMask"/> lists exactly what is included.
    /// </summary>
    public bool IncludesAllFeatures { get; set; }

    /// <summary>
    /// The features the edition includes, when <see cref="IncludesAllFeatures"/> is false.
    /// </summary>
    public ulong FeatureMask { get; set; }

    /// <summary>
    /// The edition's own values for the product's limits. A limit without one has its default.
    /// </summary>
    public List<ProductEditionLimit> Limits { get; set; } = [];

    /// <summary>
    /// Retired editions are no longer offered for new licenses.
    /// </summary>
    public bool IsRetired { get; set; }

    /// <summary>
    /// The features the edition includes, also those retired since.
    /// </summary>
    public ulong EffectiveMask => IncludesAllFeatures ? LicenseData.AllFeatures : FeatureMask;

    /// <summary>
    /// Gets the feature mask written into new keys of this edition: without retired features, unless it includes everything.
    /// </summary>
    /// <param name="features">The product's features.</param>
    /// <returns>The feature bits.</returns>
    public ulong GetOfferedMask(IEnumerable<ProductFeature> features) => IncludesAllFeatures
        ? LicenseData.AllFeatures
        : features.Where(f => !f.IsRetired).Aggregate(0UL, (mask, f) => mask | f.Mask) & FeatureMask;
}
