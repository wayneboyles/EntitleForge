using EntitleForge.Admin.Settings;

namespace EntitleForge.Admin.Email;

/// <summary>
/// Reads, checks, tests and saves the email settings for the settings page. The stored password never leaves this class.
/// </summary>
/// <param name="store">The settings in the database.</param>
/// <param name="logger">The logger.</param>
public sealed class EmailSettingsService(SettingsStore store, ILogger<EmailSettingsService> logger)
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Reads the settings, without the password.
    /// </summary>
    /// <returns>The settings, with a null password, and whether a password is stored.</returns>
    public async Task<(SettingsSnapshot<EmailSettings> Current, bool HasPassword)> GetAsync()
    {
        var current = await store.GetAsync<EmailSettings>();
        return (current with { Value = current.Value with { Password = null } }, current.Value.Password is not null);
    }

    /// <summary>
    /// Checks and saves the settings.
    /// </summary>
    /// <param name="edited">The new settings. With a user name and no password, the stored password is kept.</param>
    /// <param name="version">The version the user was editing.</param>
    /// <param name="by">Who makes the change.</param>
    /// <returns>A task that completes when the settings are saved. They apply to the next email.</returns>
    /// <exception cref="ArgumentException">A value is missing or wrong.</exception>
    /// <exception cref="InvalidOperationException">Someone else changed the settings since that version.</exception>
    public async Task SaveAsync(EmailSettings edited, int version, string by) =>
        await store.SaveAsync(await PrepareAsync(edited, edited.SmtpEnabled), version, by);

    /// <summary>
    /// Sends a test message through the SMTP server, with settings that need not be saved, even while SMTP is off.
    /// </summary>
    /// <param name="edited">The settings to try. With a user name and no password, the stored password is used.</param>
    /// <param name="to">The address to send to.</param>
    /// <param name="by">Who runs the test.</param>
    /// <returns>A task that completes when the server has accepted the message.</returns>
    /// <exception cref="ArgumentException">A value is missing or wrong.</exception>
    /// <exception cref="InvalidOperationException">The message could not be sent. The message says why.</exception>
    public async Task TestAsync(EmailSettings edited, string to, string by)
    {
        var settings = await PrepareAsync(edited, requireServer: true);
        to = to.Trim();
        if (!MimeKit.MailboxAddress.TryParse(to, out var address) || address.Address != to || !to.Contains('@'))
        {
            throw new ArgumentException("Enter the email address to send the test to.");
        }

        logger.LogInformation("{User} sends a test email through {Host}:{Port}", by, settings.Host, settings.Port);
        using var timeout = new CancellationTokenSource(TestTimeout);
        try
        {
            await SmtpTransport.SendAsync(settings, new EmailMessage(to, "EntitleForge test email",
                "This is a test. EntitleForge can send email with these settings.",
                "<p>This is a test. EntitleForge can send email with these settings.</p>"), timeout.Token);
        }
        catch (OperationCanceledException ex)
        {
            throw new InvalidOperationException($"{settings.Host} did not finish within {TestTimeout.TotalSeconds:0} seconds. Check the host, the port and the encryption.", ex);
        }
        catch (Exception ex)
        {
            // Whatever went wrong is the result of the test: name lookup, connection, certificate, sign-in or a refused message.
            throw new InvalidOperationException(ex.Message, ex);
        }
    }

    // Cleans up and checks what was typed, and fills in the stored password.
    private async Task<EmailSettings> PrepareAsync(EmailSettings edited, bool requireServer)
    {
        var settings = edited with
        {
            From = edited.From.Trim(),
            FromName = edited.FromName.Trim(),
            Host = NullIfBlank(edited.Host),
            UserName = NullIfBlank(edited.UserName),
            Password = string.IsNullOrEmpty(edited.Password) ? null : edited.Password,
        };
        settings.Validate(requireServer);
        if (settings.UserName is null)
        {
            return settings with { Password = null };
        }

        if (settings.Password is not null)
        {
            return settings;
        }

        var stored = (await store.GetAsync<EmailSettings>()).Value;
        if (stored.Password is null)
        {
            throw new ArgumentException("Enter the password.");
        }

        // Otherwise anyone at an Administrator's screen could have the password sent to a server of their own.
        if (!string.Equals(settings.Host, stored.Host, StringComparison.OrdinalIgnoreCase) || settings.Port != stored.Port || settings.Security != stored.Security)
        {
            throw new ArgumentException("Enter the password again. The saved one is only used with the host, port and encryption it was saved for.");
        }

        return settings with { Password = stored.Password };
    }

    private static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
