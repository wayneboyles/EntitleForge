namespace EntitleForge.Admin.Api.Contracts;

/// <summary>
/// An edition in the product catalog (<see cref="ProductDto"/>).
/// </summary>
/// <param name="Code">The edition code.</param>
/// <param name="Name">The edition's display name.</param>
/// <param name="AllFeatures">True when the edition includes every feature, including ones added later.</param>
/// <param name="Features">The keys of the features the edition includes.</param>
public sealed record CatalogEditionDto(byte Code, string Name, bool AllFeatures, IReadOnlyList<string> Features);
