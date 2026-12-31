using System.ComponentModel.DataAnnotations;

namespace EntitleForge.Admin.Data.Entities;

/// <summary>
/// A number a product's editions set, such as MaxChecks. Its values go into the generated ProductLicense.cs, not into license keys.
/// </summary>
public class ProductLimit
{
    /// <summary>
    /// The product the limit belongs to.
    /// </summary>
    public ushort ProductId { get; set; }

    /// <summary>
    /// The product the limit belongs to.
    /// </summary>
    public Product Product { get; set; } = null!;

    /// <summary>
    /// 1-255, the value in the generated Limit enum. Never reused, even after the limit is retired.
    /// </summary>
    public byte Id { get; set; }

    /// <summary>
    /// C# identifier used in the generated Limit enum, e.g. "MaxChecks".
    /// </summary>
    [Required, MaxLength(50)]
    public string Key { get; set; } = "";

    /// <summary>
    /// The limit's display name.
    /// </summary>
    [Required, MaxLength(100)]
    public string Name { get; set; } = "";

    /// <summary>
    /// An optional description, also written into the generated Limit enum.
    /// </summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// The value for editions without their own.
    /// </summary>
    public long DefaultValue { get; set; }

    /// <summary>
    /// Retired limits can't be set on editions any more, but apps that still use them keep their values.
    /// </summary>
    public bool IsRetired { get; set; }
}
