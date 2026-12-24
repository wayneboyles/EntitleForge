namespace EntitleForge.Admin.Api.Contracts;

/// <summary>
/// A product in the catalog (GET /api/v1/products), with the editions and features it offers.
/// </summary>
/// <param name="Id">The product id.</param>
/// <param name="Code">The product code, such as "acme-ops".</param>
/// <param name="Name">The product's display name.</param>
/// <param name="Description">An optional description.</param>
/// <param name="Editions">The editions offered.</param>
/// <param name="Features">The features offered.</param>
public sealed record ProductDto(ushort Id, string Code, string Name, string? Description, IReadOnlyList<CatalogEditionDto> Editions, IReadOnlyList<FeatureDto> Features);
