using System.Net;

using EntitleForge.Admin.Api;
using EntitleForge.Admin.Data;
using EntitleForge.Admin.Portal;
using EntitleForge.Admin.Tests.Fakes;
using EntitleForge.Admin.Utils;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EntitleForge.Admin.Tests.Portal;

/// <summary>
/// Tests for <see cref="PortalSetup.UsePublicEndpointGuards"/> over real connections, which all come from this machine
/// as they do from a proxy installed on it.
/// </summary>
public sealed class PublicEndpointGuardsTests : IAsyncLifetime
{
    private SettingsDatabase _database = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Creates the database with the portal's settings.
    /// </summary>
    /// <returns>A task that completes when the database is ready.</returns>
    public async ValueTask InitializeAsync() => _database = await SettingsDatabase.CreateAsync();

    /// <summary>
    /// Closes the database.
    /// </summary>
    /// <returns>A task that completes when it is closed.</returns>
    public ValueTask DisposeAsync() => _database.DisposeAsync();

    /// <summary>
    /// Turning the portal off, or HTTPS on or off, applies to the next request.
    /// </summary>
    [Fact]
    public async Task Changed_settings_apply_without_a_restart()
    {
        await using var app = await StartAsync(knownProxy: "127.0.0.1");
        Assert.Equal(HttpStatusCode.BadRequest, (await GetAsync(app, "/portal", "203.0.113.9", "http")).StatusCode);

        await _database.Store.SaveAsync(new PortalSettings { RequireHttps = false }, 0, "alice");
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(app, "/portal", "203.0.113.9", "http")).StatusCode);

        await _database.Store.SaveAsync(new PortalSettings { Enabled = false }, 1, "alice");
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(app, "/portal", "203.0.113.9", "https")).StatusCode);
    }

    /// <summary>
    /// The portal's own port never serves the staff pages, also not while the portal is off.
    /// </summary>
    /// <param name="enabled">Whether the portal is on.</param>
    /// <param name="portal">What the portal answers.</param>
    [Theory]
    [InlineData(true, HttpStatusCode.OK)]
    [InlineData(false, HttpStatusCode.NotFound)]
    public async Task The_portal_port_never_serves_staff_pages(bool enabled, HttpStatusCode portal)
    {
        await _database.Store.SaveAsync(new PortalSettings { Enabled = enabled }, 0, "alice");
        using var free = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        free.Start();
        var port = ((IPEndPoint)free.LocalEndpoint).Port;
        free.Stop();
        await using var app = await StartAsync(knownProxy: null, port);

        Assert.Equal(portal, (await GetAsync(app, "/portal")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(app, "/local")).StatusCode);
    }

    /// <summary>
    /// The portal works over HTTP for a browser on this machine.
    /// </summary>
    [Fact]
    public async Task The_portal_allows_http_from_this_machine()
    {
        await using var app = await StartAsync(knownProxy: null);

        Assert.Equal(HttpStatusCode.OK, (await GetAsync(app, "/portal")).StatusCode);
    }

    /// <summary>
    /// Behind a proxy that isn't configured, HTTPS is still enforced and nobody counts as local.
    /// </summary>
    [Fact]
    public async Task An_unknown_proxy_does_not_make_visitors_local()
    {
        await using var app = await StartAsync(knownProxy: null);

        Assert.Equal(HttpStatusCode.BadRequest, (await GetAsync(app, "/portal", "203.0.113.9", "https")).StatusCode);
        Assert.Equal("False", await ReadAsync(await GetAsync(app, "/local", "203.0.113.9", "https")));
    }

    /// <summary>
    /// Behind a configured proxy the portal works over HTTPS, is refused over HTTP, and visitors are not local.
    /// </summary>
    [Fact]
    public async Task A_known_proxy_passes_on_the_visitor()
    {
        await using var app = await StartAsync(knownProxy: "127.0.0.1");

        Assert.Equal(HttpStatusCode.OK, (await GetAsync(app, "/portal", "203.0.113.9", "https")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await GetAsync(app, "/portal", "203.0.113.9", "http")).StatusCode);
        Assert.Equal("False", await ReadAsync(await GetAsync(app, "/local", "203.0.113.9", "https")));
    }

    /// <summary>
    /// A proxy can be trusted by its range, as Docker may give it another address each time.
    /// </summary>
    [Theory]
    [InlineData("127.0.0.0/8", HttpStatusCode.OK)]
    [InlineData("127.0.0.1/8", HttpStatusCode.OK)]
    [InlineData("172.18.0.0/16", HttpStatusCode.BadRequest)]
    public async Task A_proxy_is_known_by_its_range(string range, HttpStatusCode expected)
    {
        await using var app = await StartAsync(range);

        Assert.Equal(expected, (await GetAsync(app, "/portal", "203.0.113.9", "https")).StatusCode);
    }

    /// <summary>
    /// A mistake in the setting stops the app with a message that names it. So does a range that trusts everyone.
    /// </summary>
    [Theory]
    [InlineData("proxy.example.com")]
    [InlineData("172.18.0.0/33")]
    [InlineData("0.0.0.0/0")]
    [InlineData("::/0")]
    public async Task A_bad_proxy_setting_is_refused(string value)
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync(value));

        Assert.Contains(value, error.Message);
    }

    /// <summary>
    /// A visitor can't pose as local by sending the header too: the proxy adds the real address after it.
    /// </summary>
    [Fact]
    public async Task A_visitor_cannot_claim_to_be_local()
    {
        await using var app = await StartAsync(knownProxy: "127.0.0.1");

        Assert.Equal("False", await ReadAsync(await GetAsync(app, "/local", "127.0.0.1, 203.0.113.9", "https")));
    }

    private async Task<WebApplication> StartAsync(string? knownProxy, int? portalPort = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://127.0.0.1:{portalPort ?? 0}");
        if (knownProxy is not null)
        {
            builder.Configuration.AddInMemoryCollection([new("Api:KnownProxies:0", knownProxy)]);
        }

        if (portalPort is not null)
        {
            builder.Configuration.AddInMemoryCollection([new("Portal:Port", portalPort.ToString())]);
        }

        // The API's key authentication needs these to start. No test sends a key, so the database is never opened.
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddDbContextFactory<AdminDbContext>(o => o.UseSqlite("Data Source=:memory:"));
        builder.Services.AddSingleton(_database.Store);
        builder.Services.AddLicenseApi(builder.Configuration);
        var app = builder.Build();
        app.UsePublicEndpointGuards();
        app.MapGet("/portal", () => "portal");
        app.MapGet("/local", context => context.Response.WriteAsync(LocalRequest.IsLocal(context).ToString(), context.RequestAborted));
        await app.StartAsync(Ct);
        return app;
    }

    private static async Task<HttpResponseMessage> GetAsync(WebApplication app, string path, string? forwardedFor = null, string? forwardedProto = null)
    {
        using var client = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, app.Urls.Single() + path);
        if (forwardedFor is not null)
        {
            request.Headers.Add("X-Forwarded-For", forwardedFor);
            request.Headers.Add("X-Forwarded-Proto", forwardedProto);
        }

        return await client.SendAsync(request, Ct);
    }

    private static Task<string> ReadAsync(HttpResponseMessage response) => response.Content.ReadAsStringAsync(Ct);
}
