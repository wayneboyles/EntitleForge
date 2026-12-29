using System.Net;

using EntitleForge.Admin.Email;
using EntitleForge.Admin.Portal;
using EntitleForge.Admin.Settings;
using EntitleForge.Admin.Tests.Fakes;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EntitleForge.Admin.Tests.Portal;

/// <summary>
/// Tests for <see cref="PortalBranding"/>: what it accepts, that text stays readable, and how the logo is served.
/// </summary>
public class PortalBrandingTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Only a color can be saved, and nothing else ever reaches the page's style.
    /// </summary>
    /// <param name="color">The value.</param>
    [Theory]
    [InlineData("red")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    [InlineData("#0F766E\n")]
    [InlineData("#0F766E;background:url(//example.com)")]
    public void Anything_but_a_color_is_refused(string color)
    {
        var branding = new PortalBranding { AccentColor = color };

        Assert.Throws<ArgumentException>(branding.Validate);
        Assert.Null(branding.ToStyle());
    }

    /// <summary>
    /// The text on a button is white or dark, and links in a light color are darkened.
    /// </summary>
    [Fact]
    public void Text_stays_readable()
    {
        var dark = new PortalBranding { AccentColor = "#0F766E" }.ToStyle();
        Assert.Contains("--tblr-primary:#0f766e;", dark);
        Assert.Contains("--tblr-primary-fg:#ffffff;", dark);
        Assert.Contains("--accent-text:#0f766e;", dark);

        var light = new PortalBranding { AccentColor = "#FFD400" }.ToStyle();
        Assert.Contains("--tblr-primary:#ffd400;", light);
        Assert.Contains("--tblr-primary-fg:#182433;", light);
        Assert.DoesNotContain("--accent-text:#ffd400;", light);
    }

    /// <summary>
    /// The type is read from the file. An SVG can contain scripts, so it isn't accepted.
    /// </summary>
    [Fact]
    public void Only_images_are_accepted_as_logo()
    {
        new PortalBranding { Logo = Convert.ToBase64String(Png) }.Validate();

        Assert.Throws<ArgumentException>(new PortalBranding { Logo = Convert.ToBase64String("<svg onload='x()'/>"u8) }.Validate);
        Assert.Throws<ArgumentException>(new PortalBranding { Logo = "not base64!" }.Validate);
        Assert.Throws<ArgumentException>(new PortalBranding { Logo = Convert.ToBase64String([.. Png, .. new byte[PortalBranding.MaxLogoBytes]]) }.Validate);
    }

    /// <summary>
    /// The logo is public, because the sign-in page shows it, and there is none until it is saved.
    /// </summary>
    [Fact]
    public async Task The_logo_is_served_to_visitors()
    {
        await using var database = await SettingsDatabase.CreateAsync();
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(database.Store);
        builder.Services.AddSingleton<IEmailSender, RecordingEmailSender>();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(database.Services.GetRequiredService<Microsoft.EntityFrameworkCore.IDbContextFactory<EntitleForge.Admin.Data.AdminDbContext>>());
        builder.Services.AddCustomerPortal(builder.Configuration);
        builder.Services.AddAntiforgery();
        await using var app = builder.Build();
        app.UsePublicEndpointGuards();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapPortalEndpoints();
        await app.StartAsync(Ct);
        using var browser = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/portal/logo", Ct)).StatusCode);

        await database.Store.SaveAsync(new PortalBranding { Logo = Convert.ToBase64String(Png) }, 0, "alice");
        var response = await browser.GetAsync("/portal/logo?v=1", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal(Png, await response.Content.ReadAsByteArrayAsync(Ct));
    }
}
