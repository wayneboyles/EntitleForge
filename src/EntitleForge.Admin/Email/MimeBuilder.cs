using MimeKit;

namespace EntitleForge.Admin.Email;

/// <summary>
///     Turns an <see cref="EmailMessage" /> into a MIME message.
/// </summary>
internal static class MimeBuilder
{
    /// <summary>
    ///     Builds the MIME message, with the configured sender.
    /// </summary>
    /// <param name="options">Email settings, for the sender.</param>
    /// <param name="message">The message.</param>
    /// <returns>The MIME message, with plain text and HTML parts.</returns>
    public static MimeMessage Build(EmailOptions options, EmailMessage message)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(options.FromName, options.From));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = message.Subject;
        mime.Body = new BodyBuilder { TextBody = message.TextBody, HtmlBody = message.HtmlBody }.ToMessageBody();
        return mime;
    }
}