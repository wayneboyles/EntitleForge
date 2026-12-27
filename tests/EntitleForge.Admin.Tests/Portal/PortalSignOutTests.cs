using System.Net;

using EntitleForge.Admin.Data;
using EntitleForge.Admin.Identity;
using EntitleForge.Admin.Email;
using EntitleForge.Admin.Portal;
using EntitleForge.Admin.Tests.Fakes;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EntitleForge.Admin.Tests.Portal;

/// <summary>
/// Tests for signing out of the customer portal, with the same sign-in setup as the app: the staff account is the default.
/// </summary>
public sealed class PortalSignOutTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private WebApplication _app = null!;
    private HttpClient _browser = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Starts the portal, with stand-ins for the sign-in page and the page that has the sign-out form.
    /// </summary>
    /// <returns>A task that completes when the app is listening.</returns>
    public async ValueTask InitializeAsync()
    {
        await _connection.OpenAsync(Ct);
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
        builder.Services.AddDbContextFactory<AdminDbContext>(o => o.UseSqlite(_connection));
        builder.Services.AddAdminIdentity();
        builder.Services.AddSingleton<IEmailSender, RecordingEmailSender>();
        builder.Services.AddCustomerPortal(builder.Configuration);
        builder.Services.AddAntiforgery();
        _app = builder.Build();
        await using (var db = await _app.Services.GetRequiredService<IDbContextFactory<AdminDbContext>>().CreateDbContextAsync(Ct))
        {
            await db.Database.MigrateAsync(Ct);
        }

        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapGet("/portal/test-sign-in", http => http.SignInAsync(PortalDefaults.Scheme, PortalSignInService.CreatePrincipal("customer@example.com")));
        _app.MapGet("/portal", (HttpContext http, IAntiforgery antiforgery) => antiforgery.GetAndStoreTokens(http).RequestToken)
            .RequireAuthorization(PortalDefaults.Policy);
        _app.MapPortalEndpoints();
        await _app.StartAsync(Ct);

        _browser = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri(_app.Urls.Single()) };
    }

    /// <summary>
    /// Stops the app.
    /// </summary>
    /// <returns>A task that completes when it has stopped.</returns>
    public async ValueTask DisposeAsync()
    {
        _browser.Dispose();
        await _app.DisposeAsync();
        await _connection.DisposeAsync();
    }

    /// <summary>
    /// The sign-out button ends the customer's session.
    /// </summary>
    [Fact]
    public async Task Signing_out_ends_the_session()
    {
        await _browser.GetAsync("/portal/test-sign-in", Ct);
        var token = await _browser.GetStringAsync("/portal", Ct);

        var response = await SignOutAsync(token);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/portal/sign-in", response.Headers.Location?.OriginalString);
        Assert.False(await IsSignedInAsync());
    }

    /// <summary>
    /// Another site can't sign the customer out: it doesn't have the form's token.
    /// </summary>
    [Fact]
    public async Task Signing_out_needs_the_form_token()
    {
        await _browser.GetAsync("/portal/test-sign-in", Ct);
        await _browser.GetStringAsync("/portal", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, (await SignOutAsync("forged")).StatusCode);
        Assert.True(await IsSignedInAsync());
    }

    /// <summary>
    /// Signing out after the session has ended just goes to the sign-in page.
    /// </summary>
    [Fact]
    public async Task Signing_out_without_a_session_goes_to_sign_in()
    {
        var response = await SignOutAsync("old");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/portal/sign-in", response.Headers.Location?.OriginalString);
    }

    private Task<HttpResponseMessage> SignOutAsync(string token) =>
        _browser.PostAsync("/portal/sign-out", new FormUrlEncodedContent([new("__RequestVerificationToken", token)]), Ct);

    private async Task<bool> IsSignedInAsync() => (await _browser.GetAsync("/portal", Ct)).StatusCode == HttpStatusCode.OK;
}
