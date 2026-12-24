using EntitleForge.Admin.Data.Entities;

namespace EntitleForge.Admin.Api.Authentication;

/// <summary>
/// Names used by API key authentication: the scheme and the claims it issues.
/// </summary>
public static class ApiKeyDefaults
{
    /// <summary>
    /// The authentication scheme name.
    /// </summary>
    public const string Scheme = "ApiKey";

    /// <summary>
    /// The claim type that holds each permission the key has.
    /// </summary>
    public const string ScopeClaim = "scope";

    /// <summary>
    /// The claim type that holds each product id the key may use.
    /// </summary>
    public const string ProductClaim = "product";

    /// <summary>
    /// The <see cref="ProductClaim"/> value meaning every product.
    /// </summary>
    public const string AllProducts = "*";

    /// <summary>
    /// Gets the claim value for a permission, such as "licenses:issue".
    /// </summary>
    /// <param name="scope">A single permission.</param>
    /// <returns>The scope's name.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scope"/> is not a single known permission.</exception>
    public static string ScopeName(ApiScopes scope) => scope switch
    {
        ApiScopes.IssueLicenses => "licenses:issue",
        ApiScopes.ReadLicenses => "licenses:read",
        ApiScopes.RevokeLicenses => "licenses:revoke",
        ApiScopes.ReadCatalog => "catalog:read",
        _ => throw new ArgumentOutOfRangeException(nameof(scope)),
    };
}
