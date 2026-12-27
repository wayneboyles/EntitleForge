using System.Net;

using EntitleForge.Admin.Updates;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EntitleForge.Admin.Tests.Updates;

/// <summary>
/// Tests for finding out whether a newer version is released, with a stand-in for GitHub.
/// </summary>
public sealed class UpdateCheckerTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Only a higher version than the app's own is offered.
    /// </summary>
    /// <param name="current">The app's version.</param>
    /// <param name="tag">The latest release's tag.</param>
    /// <param name="expected">The version to offer, if any.</param>
    /// <returns>A task that completes when the test has finished.</returns>
    [Theory]
    [InlineData("0.6.0", "v0.7.0", "0.7.0")]
    [InlineData("0.9.0", "v0.10.0", "0.10.0")] // compared as numbers, not as text
    [InlineData("0.6.0", "v0.6.0", null)]
    [InlineData("0.7.0", "v0.6.0", null)] // a build that isn't released yet
    [InlineData("0.7.0-beta.1", "v0.6.0", null)]
    public async Task Only_a_newer_release_is_available(string current, string tag, string? expected)
    {
        var github = new FakeGitHub { Body = $$"""{"tag_name":"{{tag}}"}""" };
        var checker = Create(github);

        Assert.True(await checker.CheckAsync(current, Ct));
        Assert.Equal(expected, checker.AvailableVersion);
    }

    /// <summary>
    /// An answer without a version changes nothing.
    /// </summary>
    /// <param name="status">The answer's status.</param>
    /// <param name="body">The answer's text.</param>
    /// <returns>A task that completes when the test has finished.</returns>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, """{"message":"Not Found"}""")] // no release yet
    [InlineData(HttpStatusCode.OK, "<html>")]
    [InlineData(HttpStatusCode.OK, "[]")]
    [InlineData(HttpStatusCode.OK, """{"tag_name":null}""")]
    [InlineData(HttpStatusCode.OK, """{"tag_name":"<script>"}""")]
    public async Task An_unusable_answer_keeps_what_was_known(HttpStatusCode status, string body)
    {
        var github = new FakeGitHub { Body = """{"tag_name":"v0.7.0"}""" };
        var checker = Create(github);
        await checker.CheckAsync("0.6.0", Ct);

        github.Status = status;
        github.Body = body;

        Assert.False(await checker.CheckAsync("0.6.0", Ct));
        Assert.Equal("0.7.0", checker.AvailableVersion);
    }

    /// <summary>
    /// With <c>Updates:Check</c> off, GitHub is never contacted.
    /// </summary>
    /// <param name="check">The setting.</param>
    /// <param name="requests">How many requests are expected.</param>
    /// <returns>A task that completes when the test has finished.</returns>
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task The_check_can_be_turned_off(bool check, int requests)
    {
        var github = new FakeGitHub { Body = """{"tag_name":"v0.0.1"}""" };
        var checker = Create(github, check);

        await checker.StartAsync(Ct);
        if (check)
        {
            await github.Asked.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        }
        await checker.StopAsync(Ct);

        Assert.Equal(requests, github.Requests);
    }

    private static UpdateChecker Create(FakeGitHub github, bool check = true) =>
        new(github, Options.Create(new UpdateOptions { Check = check }), TimeProvider.System, NullLogger<UpdateChecker>.Instance);

    private sealed class FakeGitHub : HttpMessageHandler, IHttpClientFactory
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public string Body { get; set; } = "";

        public int Requests { get; private set; }

        public TaskCompletionSource Asked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            Asked.TrySetResult();
            return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Body) });
        }
    }
}
