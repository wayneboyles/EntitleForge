namespace EntitleForge.Admin.Data.Entities;

/// <summary>
/// The permissions an API key can have.
/// </summary>
[Flags]
public enum ApiScopes
{
    /// <summary>
    /// No permissions.
    /// </summary>
    None = 0,

    /// <summary>
    /// POST /api/v1/licenses.
    /// </summary>
    IssueLicenses = 1,

    /// <summary>
    /// GET /api/v1/licenses, including the key text.
    /// </summary>
    ReadLicenses = 2,

    /// <summary>
    /// POST /api/v1/licenses/{id}/revoke, e.g. on a refund.
    /// </summary>
    RevokeLicenses = 4,

    /// <summary>
    /// GET /api/v1/products.
    /// </summary>
    ReadCatalog = 8,
}
