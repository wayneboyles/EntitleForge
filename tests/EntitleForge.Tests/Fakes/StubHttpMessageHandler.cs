namespace EntitleForge.Tests.Fakes;

/// <summary>
/// Answers HTTP requests in memory and keeps the last one.
/// </summary>
/// <param name="respond">Creates the response.</param>
internal sealed class StubHttpMessageHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
{
    /// <summary>
    /// The method of the last request.
    /// </summary>
    public HttpMethod? Method { get; private set; }

    /// <summary>
    /// The address of the last request.
    /// </summary>
    public Uri? Url { get; private set; }

    /// <summary>
    /// The body of the last request.
    /// </summary>
    public string? Body { get; private set; }

    /// <summary>
    /// Records the request and returns the response.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Method = request.Method;
        Url = request.RequestUri;
        Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        return respond();
    }
}
