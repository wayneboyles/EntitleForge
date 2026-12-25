namespace EntitleForge.Admin.Email;

/// <summary>
/// "Email:Smtp" settings: the SMTP server mail is sent through.
/// </summary>
public sealed class SmtpOptions
{
    /// <summary>
    /// The server's host name. Leave empty to write mail to the pickup folder instead.
    /// </summary>
    public string? Host { get; set; }

    /// <summary>
    /// The server's port.
    /// </summary>
    public int Port { get; set; } = 587;

    /// <summary>
    /// StartTls (port 587), SslOnConnect (port 465) or None (only for a relay on this machine).
    /// </summary>
    public string Security { get; set; } = "StartTls";

    /// <summary>
    /// The user name to authenticate with, or empty to send without authenticating.
    /// </summary>
    public string? UserName { get; set; }

    /// <summary>
    /// Keep out of appsettings.json: set it in a settings file only the service can read, or in an environment
    /// variable (Email__Smtp__Password). Not in a Windows Service's variables: any user can read those in the registry.
    /// </summary>
    public string? Password { get; set; }
}