namespace EntitleForge.Admin.Email;

/// <summary>
///     "Email" settings. With no <see cref="SmtpOptions.Host" />, mail is written to <see cref="PickupDirectory" />
///     instead of sent.
/// </summary>
public sealed class EmailOptions
{
    /// <summary>
    ///     Sender address, e.g. "licensing@example.com". Required to send through SMTP.
    /// </summary>
    public string From { get; set; } = "licensing@localhost";

    /// <summary>
    ///     The sender's display name.
    /// </summary>
    public string FromName { get; set; } = "Licensing";

    /// <summary>
    ///     Where messages go when no SMTP server is set: one .eml file each. Defaults to "mail-outbox" in the data folder.
    /// </summary>
    public string? PickupDirectory { get; set; }

    /// <summary>
    ///     The SMTP server to send through.
    /// </summary>
    public SmtpOptions Smtp { get; set; } = new();
}