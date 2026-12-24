namespace EntitleForge.Admin.Api.Contracts;

/// <summary>
/// The customer of a license, as part of a <see cref="LicenseDto"/>.
/// </summary>
/// <param name="Id">The customer id.</param>
/// <param name="Name">The customer's name.</param>
/// <param name="Email">The customer's email address, if known.</param>
public sealed record CustomerDto(int Id, string Name, string? Email);
