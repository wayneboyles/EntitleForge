namespace EntitleForge.Checks;

/// <summary>
/// The server's answer. It is only trusted once its signature checks out (<see cref="LicenseCheckSigning"/>).
/// </summary>
/// <param name="ProductId">The product, repeated from the request.</param>
/// <param name="LicenseId">The license, repeated from the request.</param>
/// <param name="Verdict">What the server says about the license.</param>
/// <param name="Nonce">The app's nonce, repeated from the request, so the answer can't be replayed.</param>
/// <param name="ServerTimeUtc">The server's clock when it answered, used by the app to notice a clock set back.</param>
/// <param name="MachineId">
/// The machine id the verdict was given for, repeated from the request. Signed, so a "valid" answer obtained for another
/// machine (by someone rewriting the request on its way to the server) is not accepted.
/// </param>
public sealed record LicenseCheckAnswer(ushort ProductId, Guid LicenseId, LicenseCheckVerdict Verdict, string Nonce, DateTimeOffset ServerTimeUtc,
    string? MachineId = null);
