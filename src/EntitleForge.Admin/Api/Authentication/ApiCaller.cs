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
}
