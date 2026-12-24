using EntitleForge.Checks;

namespace EntitleForge.Hosting.Checks;

/// <summary>
/// Sends a <see cref="LicenseCheckRequest"/> to the license server. Replace it in tests, or to go through a proxy of your own.
/// </summary>
public interface ILicenseCheckClient
{
    /// <summary>
    /// Asks the license server about a license.
    /// </summary>
    /// <param name="serverUrl">The EntitleForge.Admin address (<see cref="Products.OnlineLicenseCheck.ServerUrl"/>).</param>
    /// <param name="request">The request to send.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>The server's signed answer, not yet verified.</returns>
    /// <exception cref="HttpRequestException">The server could not be reached or refused the request.</exception>
    Task<SignedLicenseCheck?> CheckAsync(Uri serverUrl, LicenseCheckRequest request, CancellationToken ct);
}
