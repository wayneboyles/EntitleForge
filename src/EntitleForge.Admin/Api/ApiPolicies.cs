namespace EntitleForge.Admin.Api;

/// <summary>
/// Authorization policy names for the API. Each is satisfied only by an API key with the matching permission.
/// </summary>
public static class ApiPolicies
{
    /// <summary>
    /// Issue licenses (POST /api/v1/licenses).
    /// </summary>
    public const string Issue = "api:licenses:issue";

    /// <summary>
    /// Read licenses, including their keys (GET /api/v1/licenses).
    /// </summary>
    public const string Read = "api:licenses:read";

    /// <summary>
    /// Revoke licenses (POST /api/v1/licenses/{id}/revoke).
    /// </summary>
    public const string Revoke = "api:licenses:revoke";

    /// <summary>
    /// Read the product catalog (GET /api/v1/products).
    /// </summary>
    public const string Catalog = "api:catalog:read";
}
