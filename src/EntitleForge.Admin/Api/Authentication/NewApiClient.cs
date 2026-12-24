using EntitleForge.Admin.Data.Entities;

namespace EntitleForge.Admin.Api.Authentication;

/// <summary>
/// The form for creating an API key (<see cref="ApiKeyService.CreateAsync"/>).
/// </summary>
public sealed class NewApiClient
{
    /// <summary>
    /// A name for the key, such as the system that will use it. Up to 100 characters.
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// The permissions the key has.
    /// </summary>
    public ApiScopes Scopes { get; set; } = ApiScopes.IssueLicenses | ApiScopes.ReadLicenses;

    /// <summary>
    /// True: the key may use every product, including ones added later. False: only <see cref="ProductIds"/>.
    /// </summary>
    public bool AllProducts { get; set; } = true;

    /// <summary>
    /// The products the key may use, when <see cref="AllProducts"/> is false.
    /// </summary>
    public List<ushort> ProductIds { get; set; } = [];

    /// <summary>
    /// One address or CIDR range per line. Empty = any source address.
    /// </summary>
    public string? AllowedNetworks { get; set; }

    /// <summary>
    /// When the key stops working (UTC), or null for never.
    /// </summary>
    public DateTime? ExpiresUtc { get; set; }

    /// <summary>
    /// Optional notes for staff.
    /// </summary>
    public string? Notes { get; set; }
}
