using EntitleForge.Admin.Email;
using EntitleForge.Admin.Settings;
using EntitleForge.Admin.Tests.Fakes;

using Microsoft.Extensions.DependencyInjection;

namespace EntitleForge.Admin.Tests.Email;

/// <summary>
/// Tests for <see cref="EmailSender"/>: where a message goes.
/// </summary>
public sealed class EmailSenderTests : IAsyncLifetime
{
    private static readonly EmailMessage Message = new("customer@example.com", "Hello", "Text", "<p>Text</p>");

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"entitleforge-tests-{Guid.NewGuid():N}");
    private SettingsDatabase _database = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private IEmailSender Sender => _database.Services.GetRequiredService<IEmailSender>();

    /// <summary>
    /// Creates an empty database.
    /// </summary>
    /// <returns>A task that completes when the database is ready.</returns>
    public async ValueTask InitializeAsync() => _database = await SettingsDatabase.CreateAsync(_folder);

    /// <summary>
    /// Closes the database and deletes the pickup folder.
    /// </summary>
    /// <returns>A task that completes when it is closed.</returns>
    public async ValueTask DisposeAsync()
    {
        await _database.DisposeAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    /// <summary>
    /// While SMTP is off, mail goes to the pickup folder. Once it is on, the same sender uses the server, without a restart.
    /// </summary>
    [Fact]
    public async Task A_change_applies_to_the_next_message()
    {
        await Sender.SendAsync(Message, Ct);
        Assert.Contains("licensing@localhost", await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(_folder)), Ct));

        using var server = new FakeSmtpServer();
        await _database.Store.SaveAsync(Relay(server.Port), 0, "alice");
        await Sender.SendAsync(Message, Ct);

        var received = await server.Received.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        Assert.Contains("MAIL FROM:<sender@example.com>", received);
        Assert.Contains("RCPT TO:<customer@example.com>", received);
        Assert.Single(Directory.GetFiles(_folder));
    }

    /// <summary>
    /// With a password that can't be decrypted, sending fails instead of leaving sign-in codes in files.
    /// </summary>
    [Fact]
    public async Task Unreadable_credentials_make_sending_fail()
    {
        await _database.Store.SaveAsync(Relay(25) with { UserName = "user", Password = "secret" }, 0, "alice");
        var sender = _database.WithNewKeys(_folder).GetRequiredService<IEmailSender>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendAsync(Message, Ct));
        Assert.False(Directory.Exists(_folder));
    }

    /// <summary>
    /// The test email uses the values typed in, without saving them.
    /// </summary>
    [Fact]
    public async Task A_test_email_uses_unsaved_settings()
    {
        using var server = new FakeSmtpServer();
        await _database.Services.GetRequiredService<EmailSettingsService>().TestAsync(Relay(server.Port) with { SmtpEnabled = false }, " me@example.com ", "alice");

        Assert.Contains("RCPT TO:<me@example.com>", await server.Received.WaitAsync(TimeSpan.FromSeconds(10), Ct));
        Assert.Equal(0, (await _database.Store.GetAsync<EmailSettings>(Ct)).Version);
    }

    /// <summary>
    /// A failed test says why, as an error the page shows.
    /// </summary>
    [Fact]
    public async Task A_failed_test_is_reported()
    {
        int port;
        using (var server = new FakeSmtpServer())
        {
            port = server.Port; // free again after this
        }

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _database.Services.GetRequiredService<EmailSettingsService>().TestAsync(Relay(port), "me@example.com", "alice"));
        Assert.NotEmpty(error.Message);
    }

    private static EmailSettings Relay(int port) => new()
    {
        SmtpEnabled = true, From = "sender@example.com", Host = "127.0.0.1", Port = port, Security = SmtpSecurity.None,
    };
}
