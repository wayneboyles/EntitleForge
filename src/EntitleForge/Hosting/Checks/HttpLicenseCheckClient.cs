using System.Net.Http.Json;
using EntitleForge.Checks;
using EntitleForge.Serialization;

namespace EntitleForge.Hosting.Checks;

/// <summary>
/// POSTs to {ServerUrl}/api/v1/licenses/check on EntitleForge.Admin.
/// </summary>
/// <param name="http">The HTTP client to send with.</param>
public sealed class HttpLicenseCheckClient(HttpClient http) : ILicenseCheckClient
{
    /// <summary>
    /// The path of the check endpoint, relative to the server address.
    /// </summary>
    public const string Path = "api/v1/licenses/check";

    /// <summary>
    /// Largest answer read from the server. A real one is a few hundred bytes.
    /// </summary>
    public const int MaxResponseBytes = 16 * 1024;

    /// <summary>
    /// Posts the request to the server's check endpoint.
    /// </summary>
    /// <param name="serverUrl">The EntitleForge.Admin address.</param>
    /// <param name="request">The request to send.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>The server's signed answer, not yet verified.</returns>
    /// <exception cref="HttpRequestException">The server could not be reached or refused the request.</exception>
    public async Task<SignedLicenseCheck?> CheckAsync(Uri serverUrl, LicenseCheckRequest request, CancellationToken ct)
    {
        var url = new Uri(serverUrl.AbsoluteUri.EndsWith('/') ? serverUrl : new Uri(serverUrl.AbsoluteUri + "/"), Path);
        using var response = await http.PostAsJsonAsync(url, request, LicenseCheckJson.Default.LicenseCheckRequest, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync(LicenseCheckJson.Default.SignedLicenseCheck, ct);
    }
}
