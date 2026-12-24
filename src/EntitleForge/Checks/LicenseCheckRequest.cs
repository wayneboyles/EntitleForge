namespace EntitleForge.Checks;

/// <summary>
/// What an app sends to the license server to confirm its license is still in good standing.
/// </summary>
/// <param name="ProductId">The product the license is for.</param>
/// <param name="LicenseId">The license being checked.</param>
/// <param name="MachineId">This installation's machine id, formatted, or null.</param>
/// <param name="Nonce">Random, chosen by the app. The signed answer repeats it, so an old answer can't be replayed.</param>
public sealed record LicenseCheckRequest(ushort ProductId, Guid LicenseId, string? MachineId, string Nonce);
