namespace EntitleForge.Admin.Api.Contracts;

/// <summary>
/// A reference to a product, as part of a <see cref="LicenseDto"/>.
/// </summary>
/// <param name="Id">The product id.</param>
/// <param name="Code">The product code, such as "acme-ops".</param>
/// <param name="Name">The product's display name.</param>
public sealed record ProductRefDto(ushort Id, string Code, string Name);
