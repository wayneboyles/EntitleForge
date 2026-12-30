namespace EntitleForge.Admin.Portal;

/// <summary>
/// The part of the "Portal" section that stays in the settings file. Everything else is in <see cref="PortalSettings"/>.
/// </summary>
public sealed class PortalOptions
{
    /// <summary>
    /// A port that serves only the portal (and its style sheets), like Api:Port does for the API. It must be one of the
    /// ports in Urls, which the server needs before the database is open.
    /// </summary>
    public int? Port { get; set; }
}
