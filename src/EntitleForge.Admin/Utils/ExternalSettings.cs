using EntitleForge.Admin.Caddy;

using Microsoft.Extensions.Configuration.Json;

namespace EntitleForge.Admin.Utils;

/// <summary>
/// Reads a settings file kept outside the app's folder, such as /etc/entitleforge/appsettings.json, so an update that
/// replaces the app leaves the settings alone.
/// </summary>
public static class ExternalSettings
{
    /// <summary>
    /// The setting that says where the file is. Installers set it. It is never guessed from a well-known folder, or a
    /// development copy could open the database of an installed one.
    /// </summary>
    public const string PathKey = "Admin:SettingsFile";

    /// <summary>
    /// Adds the file named by <see cref="PathKey"/>, if any. It overrides the app's own settings files; environment
    /// variables and the command line still override it.
    /// </summary>
    /// <param name="configuration">The app's configuration.</param>
    /// <param name="contentRoot">The folder a relative path starts from.</param>
    /// <exception cref="FileNotFoundException">The file is missing. Starting without it could create a new, empty database
    /// in the default folder.</exception>
    public static void Add(ConfigurationManager configuration, string contentRoot)
    {
        if (configuration[PathKey] is not { Length: > 0 } configured)
        {
            return;
        }

        var path = PathUtils.Resolve(configured, contentRoot);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"The settings file '{path}' ({PathKey}) doesn't exist, or this account can't open its folder.", path);
        }

        AddFile(configuration, path);
    }

    /// <summary>
    /// Adds the settings that the Windows installer wrote for Caddy, if it set that up. They override the app's settings files.
    /// </summary>
    /// <param name="configuration">The app's configuration.</param>
    /// <param name="contentRoot">The folder with the app's settings files.</param>
    public static void AddCaddy(ConfigurationManager configuration, string contentRoot)
    {
        var path = Path.Combine(contentRoot, CaddySite.SettingsFile);
        if (File.Exists(path))
        {
            AddFile(configuration, path);
        }
    }

    private static void AddFile(ConfigurationManager configuration, string path)
    {
        var source = new JsonConfigurationSource { Path = path, Optional = false };
        source.ResolveFileProvider();

        // Right after the last settings file. Environment variables and the command line come later in the list, and win.
        IList<IConfigurationSource> sources = configuration.Sources;
        var last = sources.Select((s, i) => s is JsonConfigurationSource ? i : -1).DefaultIfEmpty(-1).Max();
        sources.Insert(last + 1, source);
    }
}
