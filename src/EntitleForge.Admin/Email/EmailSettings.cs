using EntitleForge.Admin.Settings;

using MimeKit;

namespace EntitleForge.Admin.Email;

/// <summary>
/// The email settings, which Administrators change on the settings page.
/// </summary>
public sealed record EmailSettings : ISettingsSection
{
    /// <inheritdoc />
    public static string SectionName => "Email";

    /// <summary>
    /// True to send through the SMTP server; false to write messages to <see cref="EmailOptions.PickupDirectory"/>.
    /// </summary>
    public bool SmtpEnabled { get; set; }

    /// <summary>
    /// The sender's address, such as "licensing@example.com".
    /// </summary>
    public string From { get; set; } = "licensing@localhost";

    /// <summary>
    /// The sender's display name.
    /// </summary>
    public string FromName { get; set; } = "Licensing";

    /// <summary>
    /// The SMTP server's host name.
    /// </summary>
    public string? Host { get; set; }

    /// <summary>
    /// The SMTP server's port.
    /// </summary>
    public int Port { get; set; } = 587;

    /// <summary>
    /// How the connection is encrypted.
    /// </summary>
    public SmtpSecurity Security { get; set; } = SmtpSecurity.StartTls;

    /// <summary>
    /// The user name to sign in with, or null for a server that doesn't need it.
    /// </summary>
    [Sensitive]
    public string? UserName { get; set; }

    /// <summary>
    /// The password to sign in with.
    /// </summary>
    [Sensitive]
    public string? Password { get; set; }

    /// <summary>
    /// Replaces the text a record makes of all its values, so the password can't end up in a log.
    /// </summary>
    /// <returns>The section's name.</returns>
    public override string ToString() => SectionName;

    /// <summary>
    /// Checks everything except the password.
    /// </summary>
    /// <param name="requireServer">True if a server must be set.</param>
    /// <exception cref="ArgumentException">A value is missing or wrong. The message is for the user.</exception>
    public void Validate(bool requireServer)
    {
        if (!MailboxAddress.TryParse(From, out var from) || from.Address != From || From.IndexOf('@') is var at && (at < 1 || at == From.Length - 1))
        {
            throw new ArgumentException("Enter the sender address as a plain email address, such as licensing@example.com.");
        }

        if (FromName.Any(char.IsControl))
        {
            throw new ArgumentException("The sender name can't contain line breaks or other control characters.");
        }

        if (string.IsNullOrEmpty(Host))
        {
            if (requireServer)
            {
                throw new ArgumentException("Enter the SMTP server's host name.");
            }
        }
        else if (Uri.CheckHostName(Host) == UriHostNameType.Unknown)
        {
            throw new ArgumentException("Enter only the SMTP server's host name, such as smtp.example.com, without \"smtp://\" or a port.");
        }

        if (Port is < 1 or > 65535)
        {
            throw new ArgumentException("The port must be from 1 to 65535.");
        }

        if (!Enum.IsDefined(Security))
        {
            throw new ArgumentException("Choose how the connection is encrypted.");
        }

        if (Security == SmtpSecurity.None && UserName is not null)
        {
            throw new ArgumentException("Choose STARTTLS or TLS to sign in. Without encryption, the user name and password would cross the network in clear text.");
        }
    }
}
