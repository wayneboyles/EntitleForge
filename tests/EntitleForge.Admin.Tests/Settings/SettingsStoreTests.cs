using EntitleForge.Admin.Email;
using EntitleForge.Admin.Settings;
using EntitleForge.Admin.Tests.Fakes;

using Microsoft.Extensions.DependencyInjection;

namespace EntitleForge.Admin.Tests.Settings;

/// <summary>
/// Tests for <see cref="SettingsStore"/>, with the email settings as the section.
/// </summary>
public sealed class SettingsStoreTests : IAsyncLifetime
{
    private static readonly EmailSettings Values = new()
    {
        SmtpEnabled = true, From = "a@example.com", Host = "smtp.example.com", Port = 465, Security = SmtpSecurity.SslOnConnect,
        UserName = "the-user", Password = "the-password",
    };

    private SettingsDatabase _database = null!;

    /// <summary>
    /// Creates an empty database.
    /// </summary>
    /// <returns>A task that completes when the database is ready.</returns>
    public async ValueTask InitializeAsync() => _database = await SettingsDatabase.CreateAsync();

    /// <summary>
    /// Closes the database.
    /// </summary>
    /// <returns>A task that completes when it is closed.</returns>
    public ValueTask DisposeAsync() => _database.DisposeAsync();

    /// <summary>
    /// A new install has the defaults: SMTP is off.
    /// </summary>
    [Fact]
    public async Task Without_stored_settings_the_defaults_apply()
    {
        var current = await _database.Store.GetAsync<EmailSettings>(TestContext.Current.CancellationToken);

        Assert.Equal(new EmailSettings(), current.Value);
        Assert.False(current.Value.SmtpEnabled);
        Assert.Equal(0, current.Version);
        Assert.Null(current.UpdatedBy);
    }

    /// <summary>
    /// Every value comes back as it was saved, with who saved it.
    /// </summary>
    [Fact]
    public async Task Saved_settings_are_read_back()
    {
        await _database.Store.SaveAsync(Values, 0, "alice");
        var current = await _database.Store.GetAsync<EmailSettings>(TestContext.Current.CancellationToken);

        Assert.Equal(Values, current.Value);
        Assert.Equal(1, current.Version);
        Assert.Equal("alice", current.UpdatedBy);
        Assert.Empty(current.Unreadable);
    }

    /// <summary>
    /// The user name and password are encrypted in the database; the rest isn't.
    /// </summary>
    [Fact]
    public async Task Sensitive_values_are_encrypted()
    {
        await _database.Store.SaveAsync(Values, 0, "alice");
        var json = await _database.ReadJsonAsync("Email");

        Assert.DoesNotContain("the-user", json);
        Assert.DoesNotContain("the-password", json);
        Assert.Contains("smtp.example.com", json);
    }

    /// <summary>
    /// After a restore without the encryption keys, only the sensitive values are lost, and the caller is told.
    /// </summary>
    [Fact]
    public async Task Values_encrypted_with_lost_keys_are_reported()
    {
        await _database.Store.SaveAsync(Values, 0, "alice");
        var current = await _database.WithNewKeys().GetRequiredService<SettingsStore>().GetAsync<EmailSettings>(TestContext.Current.CancellationToken);

        Assert.Equal(["Password", "UserName"], current.Unreadable.Order());
        Assert.Equal(Values with { UserName = null, Password = null }, current.Value);
    }

    /// <summary>
    /// A save based on old values is refused, for the first save and for later ones.
    /// </summary>
    [Fact]
    public async Task A_change_by_someone_else_is_not_overwritten()
    {
        await _database.Store.SaveAsync(Values, 0, "alice");
        await Assert.ThrowsAsync<InvalidOperationException>(() => _database.Store.SaveAsync(new EmailSettings(), 0, "bob"));

        await _database.Store.SaveAsync(Values with { Port = 2525 }, 1, "alice");
        await Assert.ThrowsAsync<InvalidOperationException>(() => _database.Store.SaveAsync(new EmailSettings(), 1, "bob"));

        Assert.Equal(2525, (await _database.Store.GetAsync<EmailSettings>(TestContext.Current.CancellationToken)).Value.Port);
    }

    /// <summary>
    /// A secret in a nested object would be stored in clear text, so such a section is refused.
    /// </summary>
    [Fact]
    public async Task A_section_with_nested_values_is_refused() =>
        await Assert.ThrowsAnyAsync<Exception>(() => _database.Store.SaveAsync(new NestedSettings(), 0, "alice"));

    private sealed class NestedSettings : ISettingsSection
    {
        public static string SectionName => "Nested";

        public EmailSettings Inner { get; set; } = new();
    }
}
