using System.Net;
using System.Text.Json;
using EntitleForge.AspNetCore;
using EntitleForge.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EntitleForge.AspNetCore.Tests;

/// <summary>
/// Tests for <see cref="LicensingEndpointExtensions"/>, over HTTP against a real app on a free loopback port.
/// </summary>
public sealed class LicensingEndpointExtensionsTests : IDisposable
{
    private readonly TestInstallation _installation = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Disposes the signing key.
    /// </summary>
    public void Dispose() => _installation.Dispose();

    /// <summary>
    /// Without a license the endpoint answers 403 with the feature's name, and its handler doesn't run.
    /// </summary>
    [Fact]
    public async Task An_unlicensed_endpoint_returns_403_without_running()
    {
        var ran = false;
        await using var app = await StartAsync(routes => routes.MapGet("/", () => { ran = true; }).RequireFeature(TestFeature.Export));

        using var response = await GetAsync(app, "/");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal("Feature not licensed", problem.RootElement.GetProperty("title").GetString());
        Assert.Contains("Data Export", problem.RootElement.GetProperty("detail").GetString());
        Assert.False(ran);
    }

    /// <summary>
    /// Activating and removing a license takes effect on the next request, without a restart.
    /// </summary>
    [Fact]
    public async Task An_endpoint_follows_the_license()
    {
        await using var app = await StartAsync(routes => routes.MapGet("/", () => "report").RequireFeature(TestFeature.Reports));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(app, "/"));

        Activate(TestFeature.Reports);
        using (var response = await GetAsync(app, "/"))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("report", await response.Content.ReadAsStringAsync(Ct));
        }

        _installation.Service.Deactivate();
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(app, "/"));
    }

    /// <summary>
    /// An endpoint that needs several features needs all of them.
    /// </summary>
    [Fact]
    public async Task Combined_features_are_all_required()
    {
        await using var app = await StartAsync(routes => routes.MapGet("/", () => "ok").RequireFeature(TestFeature.Reports | TestFeature.Analytics));

        Activate(TestFeature.Reports);
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(app, "/"));

        Activate(TestFeature.Reports | TestFeature.Analytics);
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(app, "/"));
    }

    /// <summary>
    /// On a group, every endpoint in it is protected and the ones outside are not.
    /// </summary>
    [Fact]
    public async Task A_group_protects_all_its_endpoints()
    {
        await using var app = await StartAsync(routes =>
        {
            var group = routes.MapGroup("/reports").RequireFeature(TestFeature.Reports);
            group.MapGet("/a", () => "ok");
            group.MapGet("/b", () => "ok");
            routes.MapGet("/free", () => "ok");
        });

        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(app, "/reports/a"));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(app, "/reports/b"));
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(app, "/free"));
    }

    private static async Task<HttpResponseMessage> GetAsync(WebApplication app, string path)
    {
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        return await http.GetAsync(path, Ct);
    }

    private static async Task<HttpStatusCode> GetStatusAsync(WebApplication app, string path)
    {
        using var response = await GetAsync(app, path);
        return response.StatusCode;
    }

    private void Activate(TestFeature features) =>
        Assert.True(_installation.Service.Activate(_installation.Vendor.Issue(TestVendor.CreateLicense(features))).IsValid);

    private async Task<WebApplication> StartAsync(Action<IEndpointRouteBuilder> map)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(_installation.Service);

        var app = builder.Build();
        map(app);
        await app.StartAsync(Ct);
        return app;
    }
}
