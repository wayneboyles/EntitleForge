namespace EntitleForge.Admin.Utils;

/// <summary>
/// Where the app keeps its files. All paths are absolute.
/// </summary>
/// <param name="DataFolder">The folder with everything to back up.</param>
/// <param name="AppFolder">The folder the app is installed in.</param>
/// <param name="SettingsFile">The settings file to edit on this server.</param>
public sealed record AppPaths(string DataFolder, string AppFolder, string SettingsFile)
{
    /// <summary>
    /// Gets the database file.
    /// </summary>
    public string Database => Path.Combine(DataFolder, "licenses.db");

    /// <summary>
    /// Gets the folder with the Data Protection keys. The signing keys and the secrets in the settings can't be read without it.
    /// </summary>
    public string EncryptionKeys => Path.Combine(DataFolder, "dp-keys");

    /// <summary>
    /// Finds the app's folders and settings file. Creates the data folder.
    /// </summary>
    /// <param name="configuration">The app's configuration.</param>
    /// <param name="environment">The app's environment, for its name and content root.</param>
    /// <returns>The paths.</returns>
    public static AppPaths Create(IConfiguration configuration, IHostEnvironment environment)
    {
        var root = Path.GetFullPath(environment.ContentRootPath);
        var forEnvironment = Path.Combine(root, $"appsettings.{environment.EnvironmentName}.json");
        var settingsFile = configuration[ExternalSettings.PathKey] is { Length: > 0 } external ? PathUtils.Resolve(external, root)
            : File.Exists(forEnvironment) ? forEnvironment
            : Path.Combine(root, "appsettings.json");
        return new AppPaths(PathUtils.GetDataPath(configuration, root), root, settingsFile);
    }
}
