namespace EntitleForge.Admin.Components.Account;

/// <summary>
/// Validates the page to return to after signing in.
/// </summary>
internal static class ReturnUrl
{
    /// <summary>
    /// Accepts only a path on this site; anything else (another host, "//evil", "/\evil") becomes the dashboard.
    /// </summary>
    /// <param name="url">The requested return URL.</param>
    /// <returns>The URL when it is a safe local path, otherwise the dashboard. The root ("/") also becomes the dashboard.</returns>
    public static string Safe(string? url) =>
        url is { Length: > 1 } && url[0] == '/' && url[1] != '/' && url[1] != '\\'
            && Uri.IsWellFormedUriString(url, UriKind.Relative) && !url.StartsWith("/Account/", StringComparison.OrdinalIgnoreCase)
            ? url : Dashboard;

    /// <summary>
    /// Where signed-in users land.
    /// </summary>
    public const string Dashboard = "/dashboard";
}
