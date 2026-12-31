using EntitleForge.Admin.Caddy;
using EntitleForge.Admin.Data;
using EntitleForge.Admin.Email;
using EntitleForge.Admin.Portal;
using EntitleForge.Admin.Settings;
using EntitleForge.Admin.Tests.Fakes;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace EntitleForge.Admin.Tests.Portal;

/// <summary>
/// Tests for <see cref="PortalSettings"/>, and for how <see cref="PortalSettingsImport"/> takes over the values of older versions.
/// </summary>
public class PortalSettingsTests
{
    private const string Url = "https://licensing.example.com";

    private const string FromSetup = CaddySite.PublicUrlKey;

    /// <summary>
    /// Values from the settings file are copied, also those an Administrator would now have to correct.
    /// </summary>
    [Fact]
    public async Task The_first_start_copies_the_old_values()
    {
        await using var database = await SettingsDatabase.CreateAsync();

        var result = await ImportAsync(database, ("Enabled", "false"), ("PublicUrl", Url + "/"), ("CodeLifetimeMinutes", "90"), ("Port", "7081"));

        Assert.Equal(new PortalSettings { Enabled = false, PublicUrl = Url, CodeLifetimeMinutes = 90 }, result);
        Assert.Equal(result, (await database.Store.GetAsync<PortalSettings>(TestContext.Current.CancellationToken)).Value);
    }

    /// <summary>
    /// The empty values that installers wrote don't replace the defaults.
    /// </summary>
    [Fact]
    public async Task Empty_values_are_not_copied()
    {
        await using var database = await SettingsDatabase.CreateAsync();

        Assert.Equal(new PortalSettings(), await ImportAsync(database, ("Title", ""), ("PublicUrl", null)));
    }

    /// <summary>
    /// After the first start, the file no longer counts: not over a change made in the app, and not on a server that had no values.
    /// </summary>
    [Fact]
    public async Task Later_values_are_ignored()
    {
        await using var database = await SettingsDatabase.CreateAsync();
        await ImportAsync(database);

        Assert.Equal(new PortalSettings(), await ImportAsync(database, ("Enabled", "false")));

        await database.Store.SaveAsync(new PortalSettings { Title = "Acme" }, 1, "alice");
        Assert.Equal("Acme", (await ImportAsync(database, ("Title", "Old"))).Title);
    }

    /// <summary>
    /// The address from the Windows installer is used, on a new and on an existing server, until staff save the settings.
    /// </summary>
    [Fact]
    public async Task The_address_from_setup_is_used_once()
    {
        await using var database = await SettingsDatabase.CreateAsync();
        await ImportAsync(database);

        Assert.Equal(Url, (await ImportAsync(database, (FromSetup, Url))).PublicUrl);

        await database.Store.SaveAsync(new PortalSettings(), 2, "alice");
        Assert.Null((await ImportAsync(database, (FromSetup, Url))).PublicUrl);
    }

    /// <summary>
    /// The defaults can be saved as they are.
    /// </summary>
    [Fact]
    public void The_defaults_are_valid() => new PortalSettings().Normalize().Validate();

    /// <summary>
    /// The address goes into emailed links, so it must be complete and lead to the portal.
    /// </summary>
    /// <param name="url">The address.</param>
    /// <param name="valid">Whether it is accepted.</param>
    [Theory]
    [InlineData(Url, true)]
    [InlineData(" " + Url + "/ ", true)]
    [InlineData(Url + "/licenses", true)]
    [InlineData("http://localhost:7080", true)]
    [InlineData("", true)]
    [InlineData("licensing.example.com", false)]
    [InlineData("http://licensing.example.com", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("https://user@licensing.example.com", false)]
    [InlineData(Url + "/?a=b", false)]
    [InlineData(Url + "/portal/", false)]
    public void Only_a_usable_public_address_is_accepted(string url, bool valid) =>
        AssertValid(new PortalSettings { PublicUrl = url }, valid);

    /// <summary>
    /// Plain HTTP is accepted once the portal doesn't require HTTPS.
    /// </summary>
    [Fact]
    public void An_http_address_needs_https_to_be_optional() =>
        AssertValid(new PortalSettings { PublicUrl = "http://licensing.example.com", RequireHttps = false }, valid: true);

    /// <summary>
    /// Text that would break an email, and limits that would lock customers out or make codes easy to guess, are refused.
    /// </summary>
    [Fact]
    public void Wrong_values_are_refused()
    {
        AssertValid(new PortalSettings { Title = " " }, false);
        AssertValid(new PortalSettings { Title = "Acme\r\nBcc: x" }, false);
        AssertValid(new PortalSettings { SupportEmail = "Support <support@example.com>" }, false);
        AssertValid(new PortalSettings { SignInPostsPerMinute = 0 }, false);
        AssertValid(new PortalSettings { SessionHours = 0 }, false);
        AssertValid(new PortalSettings { MaxAttemptsPerCode = 1000 }, false);
        AssertValid(new PortalSettings { ActivityRetentionDays = 0 }, true);
    }

    /// <summary>
    /// A customer stays signed in for as long as the settings say when they sign in.
    /// </summary>
    [Fact]
    public async Task The_session_lasts_as_long_as_the_setting()
    {
        await using var database = await SettingsDatabase.CreateAsync();
        await database.Store.SaveAsync(new PortalSettings { SessionHours = 3 }, 0, "alice");
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(TimeProvider.System)
            .AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>()
            .AddSingleton(database.Store)
            .AddSingleton(database.Services.GetRequiredService<IDbContextFactory<AdminDbContext>>())
            .AddSingleton<IEmailSender, RecordingEmailSender>()
            .AddCustomerPortal(new ConfigurationBuilder().Build())
            .BuildServiceProvider();
        // Each request has its own scope, as in the app: the cookie handler belongs to one request.
        await using var first = services.CreateAsyncScope();
        await using var second = services.CreateAsyncScope();
        var http = new DefaultHttpContext { RequestServices = first.ServiceProvider };

        await services.GetRequiredService<PortalSignInService>().SignInAsync(http, "customer@example.com");

        var cookie = http.Response.Headers.SetCookie.ToString().Split(';')[0];
        var visit = new DefaultHttpContext { RequestServices = second.ServiceProvider };
        visit.Request.Path = "/portal";
        visit.Request.Headers.Cookie = cookie;
        var session = await visit.AuthenticateAsync(PortalDefaults.Scheme);
        Assert.True(session.Succeeded);
        var hours = (session.Properties!.ExpiresUtc!.Value - DateTimeOffset.UtcNow).TotalHours;
        Assert.InRange(hours, 2.9, 3.01);
    }

    private static void AssertValid(PortalSettings settings, bool valid)
    {
        var error = Record.Exception(() => settings.Normalize().Validate());
        if (valid) { Assert.Null(error); }
        else { Assert.IsType<ArgumentException>(error); }
    }

    private static Task<PortalSettings> ImportAsync(SettingsDatabase database, params (string Key, string? Value)[] file) =>
        new PortalSettingsImport(database.Store,
            new ConfigurationBuilder().AddInMemoryCollection(file.Select(v => KeyValuePair.Create(v.Key == FromSetup ? v.Key : "Portal:" + v.Key, v.Value))).Build(),
            NullLogger<PortalSettingsImport>.Instance).RunAsync();
}
