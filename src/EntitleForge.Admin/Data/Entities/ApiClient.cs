using System.ComponentModel.DataAnnotations;

namespace EntitleForge.Admin.Data.Entities;

/// <summary>
/// A system allowed to call the API, such as a checkout backend. It authenticates with a secret key that is shown once
/// when created; only its SHA-256 hash is stored.
/// </summary>
public class ApiClient
{
    /// <summary>
    /// The API client id.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// The key's name, such as the system that uses it.
    /// </summary>
    [Required, MaxLength(100)]
    public string Name { get; set; } = "";

    /// <summary>
    /// Public, random part of the key ("lak_&lt;prefix&gt;_&lt;secret&gt;") used to find the record. Safe to display.
    /// </summary>
    [Required, MaxLength(20)]
    public string KeyPrefix { get; set; } = "";

    /// <summary>
    /// SHA-256 of the secret part. The secret has 256 bits of entropy, so a fast hash is enough.
    /// </summary>
    public byte[] KeyHash { get; set; } = [];

    /// <summary>
    /// The permissions the key has.
    /// </summary>
    public ApiScopes Scopes { get; set; }

    /// <summary>
    /// When false, only the products in <see cref="ProductIds"/> may be used.
    /// </summary>
    public bool AllProducts { get; set; }

    /// <summary>
    /// The products the key may use, when <see cref="AllProducts"/> is false.
    /// </summary>
    public List<ushort> ProductIds { get; set; } = [];

    /// <summary>
    /// Source addresses or CIDR ranges allowed to use the key, e.g. "203.0.113.10" or "10.0.0.0/8". Empty = any.
    /// </summary>
    public List<string> AllowedNetworks { get; set; } = [];

    /// <summary>
    /// Optional notes for staff.
    /// </summary>
    [MaxLength(1000)]
    public string? Notes { get; set; }

    /// <summary>
    /// When the key was created (UTC).
    /// </summary>
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Who created the key.
    /// </summary>
    [MaxLength(256)]
    public string? CreatedBy { get; set; }

    /// <summary>
    /// When the key was last used (UTC, to the minute).
    /// </summary>
    public DateTime? LastUsedUtc { get; set; }

    /// <summary>
    /// The address the key was last used from.
    /// </summary>
    [MaxLength(64)]
    public string? LastUsedFrom { get; set; }

    /// <summary>
    /// When the key stops working (UTC), or null for never.
    /// </summary>
    public DateTime? ExpiresUtc { get; set; }

    /// <summary>
    /// When the key was revoked (UTC), or null.
    /// </summary>
    public DateTime? RevokedUtc { get; set; }

    /// <summary>
    /// Who revoked the key.
    /// </summary>
    [MaxLength(256)]
    public string? RevokedBy { get; set; }

    /// <summary>
    /// Checks whether the key may be used at a given time.
    /// </summary>
    /// <param name="utcNow">The time to evaluate at (UTC).</param>
    /// <returns>True when the key is neither revoked nor expired.</returns>
    public bool IsUsableAt(DateTime utcNow) => RevokedUtc is null && (ExpiresUtc is null || ExpiresUtc > utcNow);
}
