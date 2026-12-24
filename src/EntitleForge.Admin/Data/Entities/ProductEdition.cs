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
    /// Retired editions are no longer offered for new licenses.
    /// </summary>
    public bool IsRetired { get; set; }

    /// <summary>
    /// The feature mask written into keys of this edition.
    /// </summary>
    public ulong EffectiveMask => IncludesAllFeatures ? LicenseData.AllFeatures : FeatureMask;
}
