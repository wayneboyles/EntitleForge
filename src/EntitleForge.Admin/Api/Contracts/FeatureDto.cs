namespace EntitleForge.Admin.Api.Contracts;

/// <summary>
/// A feature in the product catalog (<see cref="ProductDto"/>).
/// </summary>
/// <param name="Key">The feature key, as used in requests, such as "DataExport".</param>
/// <param name="Name">The feature's display name.</param>
/// <param name="Description">An optional description.</param>
public sealed record FeatureDto(string Key, string Name, string? Description);
