namespace EntitleForge.Admin.Api.Contracts;

/// <summary>
/// The edition of a license, as part of a <see cref="LicenseDto"/>.
/// </summary>
/// <param name="Code">The edition code written into the key.</param>
/// <param name="Name">The edition's display name.</param>
public sealed record EditionDto(byte Code, string Name);
