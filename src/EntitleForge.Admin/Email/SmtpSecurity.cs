namespace EntitleForge.Admin.Email;

/// <summary>
/// How the connection to the SMTP server is encrypted. The names are stored in the database, so don't rename them.
/// </summary>
public enum SmtpSecurity
{
    /// <summary>
    /// Starts in clear text and must switch to TLS before anything is sent. Usually port 587.
    /// </summary>
    StartTls,

    /// <summary>
    /// TLS from the start. Usually port 465.
    /// </summary>
    SslOnConnect,

    /// <summary>
    /// No encryption. Only for a relay on this machine or a trusted network.
    /// </summary>
    None,
}
