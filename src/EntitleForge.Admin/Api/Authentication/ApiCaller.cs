using System.Security.Claims;

namespace EntitleForge.Admin.Api.Authentication;

/// <summary>
/// What the authenticated API client may touch.
/// </summary>
public static class ApiCaller
{
    /// <summary>
    /// Checks whether the API key may use a product.
    /// </summary>
    /// <param name="user">The authenticated API client.</param>
    /// <param name="productId">The product.</param>
    /// <returns>True when the key may use every product, or this one.</returns>
    public static bool CanUseProduct(this ClaimsPrincipal user, ushort productId) =>
        user.HasClaim(ApiKeyDefaults.ProductClaim, ApiKeyDefaults.AllProducts) || user.HasClaim(ApiKeyDefaults.ProductClaim, productId.ToString());

    /// <summary>
    /// Gets the products the API key is limited to.
    /// </summary>
    /// <param name="user">The authenticated API client.</param>
    /// <returns>The product ids, or null when the key may use every product.</returns>
    public static List<ushort>? AllowedProducts(this ClaimsPrincipal user) =>
        user.HasClaim(ApiKeyDefaults.ProductClaim, ApiKeyDefaults.AllProducts)
            ? null
            : user.FindAll(ApiKeyDefaults.ProductClaim).Select(c => ushort.Parse(c.Value)).ToList();
}
