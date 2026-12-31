using EntitleForge.Admin.Caddy;
using EntitleForge.Admin.Settings;

namespace EntitleForge.Admin.Portal;

/// <summary>
/// Moves the portal settings that versions before 0.8.6 had in the settings file, environment variables or command line
/// into the database. It happens once: after that, only the values in the database count.
/// </summary>
/// <param name="store">Keeps the settings.</param>
/// <param name="configuration">The app's configuration.</param>
/// <param name="logger">The logger.</param>
public sealed class PortalSettingsImport(SettingsStore store, IConfiguration configuration, ILogger<PortalSettingsImport> logger)
{
    // How the values of an unattended save start, unlike a user name.
    private const string ByApp = "EntitleForge (";

    /// <summary>
    /// Copies the settings if the database has none yet. Must run before the app accepts requests, or a portal that was
    /// turned off would be open for a moment.
    /// </summary>
    /// <returns>The settings that apply.</returns>
    public async Task<PortalSettings> RunAsync()
    {
        var settings = await ImportAsync();
        var current = await store.GetAsync<PortalSettings>();

        // The Windows installer knows the public address once it has set up Caddy. An address that staff entered or cleared stays.
        if (settings.PublicUrl is null && configuration[CaddySite.PublicUrlKey] is { Length: > 0 } url && current.UpdatedBy?.StartsWith(ByApp, StringComparison.Ordinal) == true)
        {
            settings = settings with { PublicUrl = url };
            await store.SaveAsync(settings, current.Version, $"{ByApp}address from setup)");
            logger.LogInformation("The customer portal's public address is now {Url}, as entered in setup", url);
        }

        return settings;
    }

    private async Task<PortalSettings> ImportAsync()
    {
        // Installers wrote empty values, which mean "not set".
        var old = new ConfigurationBuilder()
            .AddInMemoryCollection(configuration.GetSection("Portal").GetChildren()
                .Where(s => !string.IsNullOrWhiteSpace(s.Value) && !s.Key.Equals(nameof(PortalOptions.Port), StringComparison.OrdinalIgnoreCase))
                .Select(s => KeyValuePair.Create(s.Key, s.Value)))
            .Build();
        var hasOld = old.GetChildren().Any();

        var current = await store.GetAsync<PortalSettings>();
        if (current.Version == 0)
        {
            var imported = new PortalSettings();
            old.Bind(imported);
            // Not validated: these values were in use until now, and refusing them would stop the server from starting.
            imported = imported.Normalize();
            // Also saved without old values, so that a later change to the file is never picked up.
            await store.SaveAsync(imported, 0, hasOld ? $"{ByApp}from the settings file)" : $"{ByApp}defaults)");
            if (hasOld)
            {
                logger.LogInformation("The customer portal's settings were copied to the database. From now on, change them under Settings, Customer portal. "
                    + "Except for Portal:Port, they can be removed from the settings file and environment variables");
            }

            return imported;
        }

        var inFile = current.Value with { };
        old.Bind(inFile);
        if (inFile.Normalize() != current.Value)
        {
            logger.LogWarning("The settings file or environment variables have other customer portal settings than those in use. They are ignored: "
                + "change them under Settings, Customer portal. Only Portal:Port is still read from there");
        }

        return current.Value;
    }
}
