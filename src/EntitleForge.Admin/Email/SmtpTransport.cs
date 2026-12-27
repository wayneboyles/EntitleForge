using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;

namespace EntitleForge.Admin.Email;

/// <summary>
/// Sends messages through an SMTP server.
/// </summary>
internal static class SmtpTransport
{
    /// <summary>
    /// Sends a message on a connection of its own.
    /// </summary>
    /// <param name="settings">The server and the sender.</param>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Cancels sending.</param>
    /// <returns>A task that completes when the server has accepted the message.</returns>
    public static async Task SendAsync(EmailSettings settings, EmailMessage message, CancellationToken cancellationToken)
    {
        var security = settings.Security switch
        {
            SmtpSecurity.SslOnConnect => SecureSocketOptions.SslOnConnect,
            SmtpSecurity.None => SecureSocketOptions.None,
            _ => SecureSocketOptions.StartTls // fails if the server can't do TLS, rather than sending in clear text
        };
        using var client = new SmtpClient();
        await client.ConnectAsync(settings.Host!, settings.Port, security, cancellationToken);
        if (settings.UserName is not null)
        {
            await client.AuthenticateAsync(settings.UserName, settings.Password ?? "", cancellationToken);
        }

        await client.SendAsync(new SendRequest(MimeBuilder.Build(settings, message)), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}
