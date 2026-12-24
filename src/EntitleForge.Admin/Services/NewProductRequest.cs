namespace EntitleForge.Admin.Services;

/// <summary>
/// The form for creating a product (<see cref="ProductService.CreateAsync"/>).
/// </summary>
public sealed class NewProductRequest
{
    /// <summary>
    /// The product's display name.
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// The product code, such as "acme-ops": lowercase letters, digits, dots and dashes.
    /// </summary>
    public string Code { get; set; } = "";

    /// <summary>
    /// An optional description.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// The C# namespace of the generated ProductLicense.cs. Empty to suggest one from the name.
    /// </summary>
    public string ClientNamespace { get; set; } = "";

    /// <summary>
    /// Initial features, one per line as "Key" or "Key | Display name | Description". More can be added later.
    /// </summary>
    public string? InitialFeatures { get; set; }
}
