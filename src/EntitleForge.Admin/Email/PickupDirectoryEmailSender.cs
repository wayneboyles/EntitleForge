using Microsoft.Extensions.Options;

namespace EntitleForge.Admin.Email;

/// <summary>
///     Writes each message to a .eml file (open it with any mail program). For development, or until SMTP is set up.
/// </summary>
/// <param name="options">Email settings, for <see cref="EmailOptions.PickupDirectory" />.</param>
public sealed class PickupDirectoryEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    /// <summary>
    ///     Writes the message to a new .eml file in the pickup folder.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Cancels writing.</param>
    /// <returns>A task that completes when the file is written.</returns>
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var dir = options.Value.PickupDirectory!;
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.eml");
        await MimeBuilder.Build(options.Value, message).WriteToAsync(path, cancellationToken);
    }
}