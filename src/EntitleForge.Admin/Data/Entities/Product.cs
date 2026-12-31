using System.ComponentModel.DataAnnotations;

namespace EntitleForge.Admin.Data.Entities;

/// <summary>
/// A product you sell. It has its own features, editions and signing keys.
/// </summary>
public class Product
{
    /// <summary>
    /// Written into every key (uint16). Never changes once licenses exist.
    /// </summary>
    public ushort Id { get; set; }

    /// <summary>
    /// The product's display name.
    /// </summary>
    [Required, MaxLength(100)]
    public string Name { get; set; } = "";

    /// <summary>
    /// Short stable identifier, e.g. "acme-ops". It is also the machine-id scope, so the same server shows
    /// a different Machine ID in each product. Can't be changed once licenses exist.
    /// </summary>
    [Required, MaxLength(50), RegularExpression("^[a-z0-9][a-z0-9.-]*$", ErrorMessage = "Use lowercase letters, digits, dots and dashes.")]
    public string Code { get; set; } = "";

    /// <summary>
    /// An optional description, for staff and the API catalog.
    /// </summary>
    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>
    /// C# namespace for the generated ProductLicense.cs file.
    /// </summary>
    [Required, MaxLength(200), RegularExpression(@"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$", ErrorMessage = "Must be a valid C# namespace.")]
    public string ClientNamespace { get; set; } = "";

    /// <summary>
    /// When the product was created (UTC).
    /// </summary>
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Archived products are hidden from the Issue form but keep their history.
    /// </summary>
    public bool IsArchived { get; set; }

    /// <summary>
    /// The product's apps confirm their license online (POST /api/v1/licenses/check), so revoking a license stops it.
    /// Goes into the generated ProductLicense.cs: apps built before it was turned on don't check.
    /// </summary>
    public bool OnlineCheckEnabled { get; set; }

    /// <summary>
    /// How often apps confirm their license, in hours.
    /// </summary>
    [Range(1, 24 * 90)]
    public int OnlineCheckIntervalHours { get; set; } = 24;

    /// <summary>
    /// How long apps keep working when they can't reach the server, in days.
    /// </summary>
    [Range(1, 365)]
    public int OnlineCheckGraceDays { get; set; } = 14;

    /// <summary>
    /// The product's features, one per bit of the key's feature mask.
    /// </summary>
    public List<ProductFeature> Features { get; set; } = [];

    /// <summary>
    /// The product's editions (tiers).
    /// </summary>
    public List<ProductEdition> Editions { get; set; } = [];

    /// <summary>
    /// The numbers the product's editions set, such as MaxChecks.
    /// </summary>
    public List<ProductLimit> Limits { get; set; } = [];

    /// <summary>
    /// The product's signing keys.
    /// </summary>
    public List<SigningKey> SigningKeys { get; set; } = [];

    /// <summary>
    /// The licenses issued for the product.
    /// </summary>
    public List<IssuedLicense> Licenses { get; set; } = [];
}
