using System.Net;
using System.Text;
using System.Text.Json;
using EntitleForge.Checks;
using EntitleForge.Hosting.Checks;
using EntitleForge.Tests.Fakes;

namespace EntitleForge.Tests.Hosting.Checks;

/// <summary>
/// Tests for <see cref="HttpLicenseCheckClient"/>, including the JSON names that shipped apps and the server share.
/// </summary>
public sealed class HttpLicenseCheckClientTests
{
    private static readonly LicenseCheckRequest Request = new(42, Guid.Parse("00112233-4455-6677-8899-aabbccddeeff"), "AAAA-BBBB-CCCC-DDDD", "nonce");

    /// <summary>
    /// The request goes to the check endpoint below the server's address, with or without a slash at the end.
    /// </summary>
    /// <param name="serverUrl">The configured address.</param>
    /// <param name="expected">The address called.</param>
    [Theory]
    [InlineData("https://example.com", "https://example.com/api/v1/licenses/check")]
    [InlineData("https://example.com/licensing", "https://example.com/licensing/api/v1/licenses/check")]
    [InlineData("https://example.com/licensing/", "https://example.com/licensing/api/v1/licenses/check")]
    public async Task CheckAsync_posts_to_the_check_endpoint(string serverUrl, string expected)
    {
        using var handler = new StubHttpMessageHandler(() => Json(HttpStatusCode.OK, "{}"));

        await CheckAsync(handler, serverUrl);

        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal(expected, handler.Url!.AbsoluteUri);
    }

    /// <summary>
    /// The JSON names are part of the API: shipped apps send and expect exactly these.
    /// </summary>
    [Fact]
    public async Task CheckAsync_uses_the_json_names_of_the_api()
    {
        using var handler = new StubHttpMessageHandler(() => Json(HttpStatusCode.OK, """{"keyId":7,"payload":"cA==","signature":"cw=="}"""));

        var response = await CheckAsync(handler, "https://example.com/");

        Assert.Equal(new SignedLicenseCheck(7, "cA==", "cw=="), response);
        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal(["productId", "licenseId", "machineId", "nonce"], body.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal(42, body.RootElement.GetProperty("productId").GetInt32());
        Assert.Equal(Request.LicenseId, body.RootElement.GetProperty("licenseId").GetGuid());
    }

    /// <summary>
    /// An error response is reported as a failed request.
    /// </summary>
    [Fact]
    public async Task CheckAsync_throws_on_an_error_response()
    {
        using var handler = new StubHttpMessageHandler(() => Json(HttpStatusCode.TooManyRequests, "{}"));

        await Assert.ThrowsAsync<HttpRequestException>(() => CheckAsync(handler, "https://example.com/"));
    }

    private static async Task<SignedLicenseCheck?> CheckAsync(StubHttpMessageHandler handler, string serverUrl)
    {
        using var http = new HttpClient(handler, disposeHandler: false);
        return await new HttpLicenseCheckClient(http).CheckAsync(new Uri(serverUrl), Request, TestContext.Current.CancellationToken);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}
