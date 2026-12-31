namespace EntitleForge.Admin.Data.Entities;

/// <summary>
/// An edition's own value for a <see cref="ProductLimit"/>. Without one, the limit's default applies.
/// </summary>
public class ProductEditionLimit
{
    /// <summary>
    /// The product the edition and the limit belong to.
    /// </summary>
    public ushort ProductId { get; set; }

    /// <summary>
    /// The edition's code.
    /// </summary>
    public byte EditionCode { get; set; }

    /// <summary>
    /// The limit's id.
    /// </summary>
    public byte LimitId { get; set; }

    /// <summary>
    /// The value: 0 or more.
    /// </summary>
    public long Value { get; set; }
}
