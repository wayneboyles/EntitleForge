namespace EntitleForge.Admin.Email;

/// <summary>
/// The "Email" section of the settings file. Everything else about email is in <see cref="EmailSettings"/>, in the database.
/// </summary>
public sealed class EmailOptions
{
    /// <summary>
    /// Where messages go while SMTP is off: one .eml file each. Defaults to "mail-outbox" in the data folder. Not on the
    /// settings page, because it decides where the server writes files.
    /// </summary>
    public string? PickupDirectory { get; set; }
}
