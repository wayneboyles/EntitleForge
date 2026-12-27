using EntitleForge.Admin.Email;
using EntitleForge.Admin.Tests.Fakes;

using Microsoft.Extensions.DependencyInjection;

namespace EntitleForge.Admin.Tests.Email;

/// <summary>
/// Tests for <see cref="EmailSettingsService"/>: what it refuses, and how it guards the stored password.
/// </summary>
public sealed class EmailSettingsServiceTests : IAsyncLifetime
{
    private static readonly EmailSettings Valid = new()
    {
        SmtpEnabled = true, From = "a@example.com", Host = "smtp.example.com", UserName = "user", Password = "secret",
    };

    private SettingsDatabase _database = null!;

    private EmailSettingsService Service => _database.Services.GetRequiredService<EmailSettingsService>();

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
    /// The page learns that there is a password, but not which.
    /// </summary>
    [Fact]
    public async Task The_password_is_never_returned()
    {
        await Service.SaveAsync(Valid, 0, "alice");
        var (current, hasPassword) = await Service.GetAsync();

        Assert.True(hasPassword);
        Assert.Null(current.Value.Password);
        Assert.Equal("user", current.Value.UserName);
        Assert.DoesNotContain("secret", Valid.ToString());
    }

    /// <summary>
    /// Saving without typing the password keeps it.
    /// </summary>
    [Fact]
    public async Task An_empty_password_keeps_the_stored_one()
    {
        await Service.SaveAsync(Valid, 0, "alice");
        await Service.SaveAsync(Valid with { FromName = "New", Password = null }, 1, "alice");

        Assert.Equal("secret", await StoredPasswordAsync());
    }

    /// <summary>
    /// The stored password is not used with another server or weaker encryption, for saving or testing, on or off.
    /// </summary>
    /// <param name="host">The new host.</param>
    /// <param name="port">The new port.</param>
    /// <param name="security">The new encryption.</param>
    /// <param name="enabled">Whether SMTP is on.</param>
    [Theory]
    [InlineData("evil.example.com", 587, SmtpSecurity.StartTls, true)]
    [InlineData("evil.example.com", 587, SmtpSecurity.StartTls, false)]
    [InlineData("smtp.example.com", 2525, SmtpSecurity.StartTls, true)]
    [InlineData("smtp.example.com", 587, SmtpSecurity.SslOnConnect, true)]
    public async Task The_stored_password_is_not_used_with_another_server(string host, int port, SmtpSecurity security, bool enabled)
    {
        await Service.SaveAsync(Valid, 0, "alice");
        var changed = Valid with { SmtpEnabled = enabled, Host = host, Port = port, Security = security, Password = null };

        await Assert.ThrowsAsync<ArgumentException>(() => Service.SaveAsync(changed, 1, "mallory"));
        await Assert.ThrowsAsync<ArgumentException>(() => Service.TestAsync(changed, "me@example.com", "mallory"));
    }

    /// <summary>
    /// Without a user name, the stored password is removed.
    /// </summary>
    [Fact]
    public async Task Removing_the_user_name_removes_the_password()
    {
        await Service.SaveAsync(Valid, 0, "alice");
        await Service.SaveAsync(Valid with { UserName = " ", Password = null }, 1, "alice");

        Assert.Null(await StoredPasswordAsync());
    }

    /// <summary>
    /// Turning SMTP off keeps the server's details.
    /// </summary>
    [Fact]
    public async Task Turning_smtp_off_keeps_the_details()
    {
        await Service.SaveAsync(Valid, 0, "alice");
        await Service.SaveAsync(Valid with { SmtpEnabled = false, Password = null }, 1, "alice");

        Assert.Equal("smtp.example.com", (await Service.GetAsync()).Current.Value.Host);
        Assert.Equal("secret", await StoredPasswordAsync());
    }

    /// <summary>
    /// Wrong or missing values are refused.
    /// </summary>
    /// <param name="from">The sender.</param>
    /// <param name="host">The host.</param>
    /// <param name="port">The port.</param>
    /// <param name="security">The encryption.</param>
    [Theory]
    [InlineData("", "smtp.example.com", 587, SmtpSecurity.StartTls)]
    [InlineData("nobody", "smtp.example.com", 587, SmtpSecurity.StartTls)]
    [InlineData("Me <a@example.com>", "smtp.example.com", 587, SmtpSecurity.StartTls)]
    [InlineData("a@example.com", null, 587, SmtpSecurity.StartTls)]
    [InlineData("a@example.com", "smtp://smtp.example.com", 587, SmtpSecurity.StartTls)]
    [InlineData("a@example.com", "smtp.example.com:587", 587, SmtpSecurity.StartTls)]
    [InlineData("a@example.com", "smtp.example.com", 0, SmtpSecurity.StartTls)]
    [InlineData("a@example.com", "smtp.example.com", 65536, SmtpSecurity.StartTls)]
    [InlineData("a@example.com", "smtp.example.com", 25, SmtpSecurity.None)] // would send the password in clear text
    public async Task Invalid_settings_are_refused(string from, string? host, int port, SmtpSecurity security) =>
        await Assert.ThrowsAsync<ArgumentException>(() =>
            Service.SaveAsync(Valid with { From = from, Host = host, Port = port, Security = security }, 0, "alice"));

    /// <summary>
    /// A relay without encryption or sign-in is allowed.
    /// </summary>
    [Fact]
    public async Task A_local_relay_is_allowed()
    {
        await Service.SaveAsync(Valid with { Host = "localhost", Port = 25, Security = SmtpSecurity.None, UserName = null, Password = null }, 0, "alice");

        Assert.Equal(SmtpSecurity.None, (await Service.GetAsync()).Current.Value.Security);
    }

    private async Task<string?> StoredPasswordAsync() =>
        (await _database.Store.GetAsync<EmailSettings>(TestContext.Current.CancellationToken)).Value.Password;
}
