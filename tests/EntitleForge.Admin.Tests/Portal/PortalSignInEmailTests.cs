using EntitleForge.Admin.Data;
using EntitleForge.Admin.Data.Entities;
using EntitleForge.Admin.Email;
using EntitleForge.Admin.Portal;
using EntitleForge.Admin.Settings;
using EntitleForge.Admin.Tests.Fakes;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EntitleForge.Admin.Tests.Portal;

/// <summary>
/// Tests for the emails <see cref="PortalSignInService"/> sends.
/// </summary>
public sealed class PortalSignInEmailTests : IAsyncLifetime
{
    private const string Customer = "customer@example.com";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly RecordingEmailSender _email = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Creates an in-memory database with one licensed customer.
    /// </summary>
    /// <returns>A task that completes when the database is ready.</returns>
    public async ValueTask InitializeAsync()
    {
        await _connection.OpenAsync(Ct);
        await using var services = CreateServices();
        await using var db = await services.GetRequiredService<IDbContextFactory<AdminDbContext>>().CreateDbContextAsync(Ct);
        await db.Database.MigrateAsync(Ct);
        db.Licenses.Add(new IssuedLicense
        {
            Id = Guid.NewGuid(),
            Product = new Product { Id = 1, Name = "Acme Ops", Code = "acme-ops" },
            Customer = new Customer { Name = "Customer", Email = Customer },
        });
        await db.SaveChangesAsync(Ct);
    }

    /// <summary>
    /// Closes the database.
    /// </summary>
    /// <returns>A task that completes when it is closed.</returns>
    public ValueTask DisposeAsync() => _connection.DisposeAsync();

    /// <summary>
    /// Without a configured address there is no address to trust, so the email has the code and no link.
    /// </summary>
    /// <param name="publicUrl">The portal's public address.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task Without_a_public_url_only_the_code_is_sent(string? publicUrl)
    {
        var message = await RequestCodeAsync(publicUrl);

        Assert.Matches(@"\b\d{6}\b", message.TextBody);
        Assert.DoesNotContain("link", message.TextBody);
        Assert.DoesNotContain("href", message.HtmlBody);
    }

    /// <summary>
    /// The link points to the configured address.
    /// </summary>
    [Fact]
    public async Task The_link_uses_the_public_url()
    {
        var message = await RequestCodeAsync("https://licensing.example.com/");

        Assert.Contains("\nhttps://licensing.example.com/portal/sign-in/link?token=", message.TextBody);
        Assert.Contains("Acme licenses", message.Subject);
        Assert.Contains("href=\"https://licensing.example.com/portal/sign-in/link?token=", message.HtmlBody);
    }

    /// <summary>
    /// The button has the color chosen for the portal.
    /// </summary>
    [Fact]
    public async Task The_button_uses_the_portal_color()
    {
        await using (var services = CreateServices())
        {
            await services.GetRequiredService<SettingsStore>().SaveAsync(new PortalBranding { AccentColor = "#0F766E" }, version: 0, by: "test");
        }

        var message = await RequestCodeAsync("https://licensing.example.com/");

        Assert.Contains("background:#0F766E;", message.HtmlBody, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<EmailMessage> RequestCodeAsync(string? publicUrl)
    {
        await using var services = CreateServices();
        await services.GetRequiredService<SettingsStore>().SaveAsync(new PortalSettings { PublicUrl = publicUrl, Title = "Acme licenses" }, version: 0, by: "test");
        await services.GetRequiredService<PortalSignInService>().ProcessAsync(new PortalSignInRequest(Customer, "203.0.113.9"), Ct);
        return Assert.Single(_email.Sent);
    }

    private ServiceProvider CreateServices() => new ServiceCollection()
        .AddLogging()
        .AddSingleton(TimeProvider.System)
        .AddDbContextFactory<AdminDbContext>(o => o.UseSqlite(_connection))
        .AddSingleton<IEmailSender>(_email)
        .AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>()
        .AddSingleton<SettingsStore>()
        .AddSingleton<PortalActivityLog>()
        .AddSingleton<PortalSignInService>()
        .BuildServiceProvider();
}
