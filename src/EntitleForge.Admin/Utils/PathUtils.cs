using Microsoft.Extensions.Hosting.WindowsServices;

namespace EntitleForge.Admin.Utils;

/// <summary>
/// Finds the app's folders, the same way whether it runs from a console, under systemd or as a Windows Service.
/// </summary>
internal static class PathUtils
{
    private const string SettingsFile = "appsettings.json";

    /// <summary>
    /// Finds the folder that holds appsettings.json. A Windows Service starts in System32, and --reset-admin can be run
    /// from any folder, so the current folder is only used when the settings are there (as with "dotnet run").
    /// </summary>
    /// <returns>The current folder if it has the settings, otherwise the app's own folder.</returns>
    public static string GetContentRoot()
    {
        var current = Directory.GetCurrentDirectory();
        return !WindowsServiceHelpers.IsWindowsService() && File.Exists(Path.Combine(current, SettingsFile))
            ? current
            : AppContext.BaseDirectory;
    }

    /// <summary>
    /// Expands environment variables in a configured path and makes it absolute. On Windows, a path without a drive
    /// (such as "/Data") gets the drive of <paramref name="contentRoot"/>.
    /// </summary>
    /// <param name="path">The configured path.</param>
    /// <param name="contentRoot">The folder relative paths start from.</param>
    /// <returns>The absolute path.</returns>
    public static string Resolve(string path, string contentRoot) =>
        Path.GetFullPath(Environment.ExpandEnvironmentVariables(path), Path.GetFullPath(contentRoot));

    /// <summary>
    /// Finds the folder for all admin state, without creating it.
    /// </summary>
    /// <param name="configuration">The app's configuration, for "Admin:DataPath".</param>
    /// <param name="contentRoot">The folder a relative path starts from.</param>
    /// <returns>The absolute path of the data folder.</returns>
    public static string FindDataPath(IConfiguration configuration, string contentRoot) =>
        configuration["Admin:DataPath"] is { Length: > 0 } configured
            ? Resolve(configured, contentRoot)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EntitleForge");

    /// <summary>
    /// Finds the folder for all admin state, creating it if needed.
    /// </summary>
    /// <param name="configuration">The app's configuration, for "Admin:DataPath".</param>
    /// <param name="contentRoot">The folder a relative path starts from.</param>
    /// <returns>The absolute path of the data folder.</returns>
    public static string GetDataPath(IConfiguration configuration, string contentRoot)
    {
        var dataDir = FindDataPath(configuration, contentRoot);
        Directory.CreateDirectory(dataDir);

        return dataDir;
    }
}