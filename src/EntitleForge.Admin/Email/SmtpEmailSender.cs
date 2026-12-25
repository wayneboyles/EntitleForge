using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;

using Microsoft.Extensions.Options;

namespace EntitleForge.Admin.Email;

/// <summary>
/// Sends mail through the SMTP server in <see cref="EmailOptions.Smtp" />.
/// </summary>
/// <param name="options">Email settings.</param>
public sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    /// <summary>
    /// Connects to the SMTP server, authenticates when a user name is set, and sends the message.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Cancels sending.</param>
    /// <returns>A task that completes when the server has accepted the message.</returns>
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var o = options.Value;
        var security = o.Smtp.Security.ToLowerInvariant() switch
        {
            "sslonconnect" => SecureSocketOptions.SslOnConnect,
            "none" => SecureSocketOptions.None,
            _ => SecureSocketOptions.StartTls // fails if the server can't do TLS, rather than sending in clear text
        };
        using var client = new SmtpClient();
        await client.ConnectAsync(o.Smtp.Host!, o.Smtp.Port, security, cancellationToken);
        if (!string.IsNullOrEmpty(o.Smtp.UserName))
        {
            await client.AuthenticateAsync(o.Smtp.UserName, o.Smtp.Password ?? "", cancellationToken);
        }

        await client.SendAsync(new SendRequest(MimeBuilder.Build(o, message)), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}