using System.ComponentModel.DataAnnotations;

namespace EntitleForge.Admin.Data.Entities;

/// <summary>
/// An ECDSA P-256 key pair belonging to one product.
/// </summary>
public class SigningKey
{
    /// <summary>
    /// The product the key belongs to.
    /// </summary>
    public ushort ProductId { get; set; }

    /// <summary>
    /// The product the key belongs to.
    /// </summary>
    public Product Product { get; set; } = null!;

    /// <summary>
    /// 1-255, unique within the product, and written into every key it signs.
    /// </summary>
    public byte Id { get; set; }

    /// <summary>
    /// The key's display name, such as "Production 2026".
    /// </summary>
    [Required, MaxLength(100)]
    public string Name { get; set; } = "";

    /// <summary>
    /// SubjectPublicKeyInfo (DER). Goes into the product's generated ProductLicense.cs.
    /// </summary>
    public byte[] PublicKey { get; set; } = [];

    /// <summary>
    /// PKCS#8 private key, encrypted with ASP.NET Core Data Protection.
    /// </summary>
    public byte[] ProtectedPrivateKey { get; set; } = [];

    /// <summary>
    /// When the key was created or imported (UTC).
    /// </summary>
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// The key the product's new licenses are signed with. Exactly one per product is active.
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// Whether the app trusts it: included in the generated file. Untick to stop trusting a retired key.
    /// </summary>
    public bool IsTrusted { get; set; } = true;
}
