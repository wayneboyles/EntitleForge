using System.ComponentModel.DataAnnotations;

namespace EntitleForge.Admin.Data.Entities;

/// <summary>
/// One licensable capability of a product. It maps to one bit of the key's 64-bit feature mask.
/// </summary>
public class ProductFeature
{
    /// <summary>
    /// The product the feature belongs to.
    /// </summary>
    public ushort ProductId { get; set; }

    /// <summary>
    /// The product the feature belongs to.
    /// </summary>
    public Product Product { get; set; } = null!;

    /// <summary>
    /// 0-63. Never reused, even after the feature is retired: keys in the field depend on it.
    /// </summary>
    public byte Bit { get; set; }

    /// <summary>
    /// C# identifier used in the generated Feature enum, e.g. "DataExport".
    /// </summary>
    [Required, MaxLength(50), RegularExpression("^[A-Z][A-Za-z0-9]*$", ErrorMessage = "Use a PascalCase identifier, e.g. DataExport.")]
    public string Key { get; set; } = "";

    /// <summary>
    /// The feature's display name.
    /// </summary>
    [Required, MaxLength(100)]
    public string Name { get; set; } = "";

    /// <summary>
    /// An optional description, also written into the generated Feature enum.
    /// </summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// Retired features are no longer offered, but their bit stays reserved.
    /// </summary>
    public bool IsRetired { get; set; }

    /// <summary>
    /// The feature's bit as a mask.
    /// </summary>
    public ulong Mask => 1UL << Bit;
}
