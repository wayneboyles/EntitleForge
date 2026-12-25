using EntitleForge.Admin.Data.Entities;

namespace EntitleForge.Admin.Components.Shared;

/// <summary>
/// How portal activity is shown to staff.
/// </summary>
public static class PortalActivityView
{
    /// <summary>
    /// Filter groups offered on the activity page.
    /// </summary>
    public static readonly (string Value, string Label, PortalActivityKind[] Kinds)[] Filters =
    [
        ("sign-ins", "Sign-ins", [PortalActivityKind.SignedIn]),
        ("problems", "Wrong codes and limits", [PortalActivityKind.WrongCode, PortalActivityKind.CodeLimitReached, PortalActivityKind.MachineRefused]),
        ("codes", "Codes emailed", [PortalActivityKind.CodeSent]),
        ("machines", "Machine registrations", [PortalActivityKind.MachineRegistered, PortalActivityKind.MachineChanged, PortalActivityKind.MachineRefused]),
        ("downloads", "Downloads", [PortalActivityKind.LicenseDownloaded]),
    ];

    /// <summary>
    /// Gets how a kind of activity is displayed.
    /// </summary>
    /// <param name="kind">The kind of activity.</param>
    /// <returns>Its label, badge color and icon name.</returns>
    public static (string Label, string Color, string Icon) Describe(PortalActivityKind kind) => kind switch
    {
        PortalActivityKind.SignedIn => ("Signed in", "green", "user-check"),
        PortalActivityKind.SignedOut => ("Signed out", "secondary", "logout"),
        PortalActivityKind.CodeSent => ("Code emailed", "blue", "mail"),
        PortalActivityKind.CodeLimitReached => ("Code limit reached", "orange", "clock"),
        PortalActivityKind.WrongCode => ("Wrong code", "red", "alert-circle"),
        PortalActivityKind.LicenseDownloaded => ("Downloaded", "azure", "download"),
        PortalActivityKind.MachineRegistered => ("Machine registered", "purple", "device-desktop"),
        PortalActivityKind.MachineChanged => ("Machine moved", "purple", "replace"),
        PortalActivityKind.MachineRefused => ("Machine refused", "orange", "ban"),
        _ => (kind.ToString(), "secondary", "info-circle"),
    };

    /// <summary>
    /// Describes the browser and OS of a user agent, such as "Edge on Windows"; good enough to tell a customer's devices apart.
    /// </summary>
    /// <param name="userAgent">The User-Agent header recorded with the activity.</param>
    /// <returns>A short description, or "—" when there is none.</returns>
    public static string Browser(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return "—";
        }

        var ua = userAgent;
        var browser = ua.Contains("Edg/") ? "Edge"
            : ua.Contains("OPR/") ? "Opera"
            : ua.Contains("Firefox/") ? "Firefox"
            : ua.Contains("Chrome/") ? "Chrome"
            : ua.Contains("Safari/") ? "Safari"
            : null;
        var os = ua.Contains("Windows") ? "Windows"
            : ua.Contains("iPhone") || ua.Contains("iPad") ? "iOS"
            : ua.Contains("Mac OS X") ? "macOS"
            : ua.Contains("Android") ? "Android"
            : ua.Contains("Linux") ? "Linux"
            : null;
        return (browser, os) switch
        {
            (null, null) => ua.Length > 40 ? ua[..40] + "…" : ua,
            (null, _) => os!,
            (_, null) => browser,
            _ => $"{browser} on {os}",
        };
    }
}
