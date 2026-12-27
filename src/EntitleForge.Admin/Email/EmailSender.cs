using EntitleForge.Admin.Settings;

using Microsoft.Extensions.Options;

namespace EntitleForge.Admin.Email;

/// <summary>
/// Sends mail as the settings page says at that moment: through the SMTP server or, while SMTP is off, to .eml files in the
/// pickup folder.
/// </summary>
/// <param name="store">The settings in the database.</param>
/// <param name="options">Where the pickup folder is.</param>
public sealed class EmailSender(SettingsStore store, IOptions<EmailOptions> options) : IEmailSender
{
    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The SMTP user name or password can't be decrypted.</exception>
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var current = await store.GetAsync<EmailSettings>(cancellationToken);
        if (!current.Value.SmtpEnabled)
        {
            var folder = options.Value.PickupDirectory!;
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.eml");
            await MimeBuilder.Build(current.Value, message).WriteToAsync(path, cancellationToken);
            return;
        }

        // Not the pickup folder instead: that would hide the problem and leave sign-in codes in files.
        if (current.Unreadable.Count > 0)
        {
            throw new InvalidOperationException(EmailSetup.UnreadableMessage);
        }

        await SmtpTransport.SendAsync(current.Value, message, cancellationToken);
    }
}
