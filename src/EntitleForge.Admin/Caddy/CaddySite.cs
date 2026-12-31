using System.Text.Json;

using EntitleForge.Admin.Api;
using EntitleForge.Admin.Portal;

namespace EntitleForge.Admin.Caddy;

/// <summary>
/// How Caddy passes visitors on to EntitleForge: the contents of the files that setup writes for both.
/// </summary>
/// <param name="Name">The public name, such as licensing.example.com.</param>
/// <param name="Upstream">Where the staff pages listen, such as 127.0.0.1:7080.</param>
/// <param name="PortalUpstream">The port that serves only the portal, or null when the staff pages are public too.</param>
/// <param name="ApiUpstream">The port that serves only the API, or null when the staff pages are public too.</param>
/// <param name="Settings">The settings EntitleForge needs behind this Caddy, as JSON.</param>
public sealed record CaddySite(string Name, string Upstream, string? PortalUpstream, string? ApiUpstream, string Settings)
{
    /// <summary>
    /// The settings file that setup writes next to the app's own. Removing Caddy deletes it, so the administrator's file is
    /// never changed.
    /// </summary>
    public const string SettingsFile = "appsettings.Caddy.json";

    /// <summary>
    /// The setting with the public address, for the customer portal's own settings in the database.
    /// </summary>
    public const string PublicUrlKey = "Caddy:PublicUrl";

    /// <summary>
    /// The line of the Caddyfile that brings in the site.
    /// </summary>
    public const string Import = "import sites/*.caddy";

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>
    /// Works out how to reach EntitleForge with its current settings.
    /// </summary>
    /// <param name="name">The public name.</param>
    /// <param name="staffPages">Whether the staff pages become public too.</param>
    /// <param name="configuration">The app's configuration.</param>
    /// <param name="portsInUse">Ports on this computer that something already listens on.</param>
    /// <returns>The site.</returns>
    /// <exception cref="InvalidOperationException">EntitleForge has settings that setup can't work with.</exception>
    public static CaddySite Create(string name, bool staffPages, IConfiguration configuration, IReadOnlyCollection<int> portsInUse)
    {
        if (configuration.GetSection("Kestrel:Endpoints").GetChildren().Any())
        {
            throw new InvalidOperationException("The settings file uses Kestrel:Endpoints, which setup can't combine with Caddy. Set up the proxy by hand.");
        }

        name = name.ToLowerInvariant();
        var urls = (configuration["Urls"] ?? "http://localhost:7080").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        int? portalPort = configuration.GetSection("Portal").Get<PortalOptions>()?.Port;
        var api = configuration.GetSection("Api").Get<ApiOptions>() ?? new ApiOptions();

        // The staff pages are on the first address that isn't reserved for something else.
        var addresses = urls.Select(BindingAddress.Parse).ToList();
        var main = addresses.FirstOrDefault(a => a.Scheme == "http" && a.Port != portalPort && a.Port != api.Port)
            ?? throw new InvalidOperationException("The setting Urls has no http address for the staff pages, so Caddy can't reach EntitleForge.");

        var publicUrl = $"https://{name}";
        var settings = new Dictionary<string, object> { ["Caddy"] = new { PublicUrl = publicUrl } };
        // Named instead of numbered, so they add to a list in the administrator's file rather than replacing its entries.
        var apiSettings = new Dictionary<string, object>
        {
            ["KnownProxies"] = new Dictionary<string, string> { ["Caddy4"] = "127.0.0.1", ["Caddy6"] = "::1" }
        };
        if (string.IsNullOrWhiteSpace(api.PublicUrl) || api.PublicUrl == configuration[PublicUrlKey])
        {
            apiSettings["PublicUrl"] = publicUrl;
        }

        string? portal = null, apiUpstream = null;
        if (!staffPages)
        {
            var taken = portsInUse.Concat(addresses.Select(a => a.Port)).ToHashSet();
            var p = Reserve(portalPort);
            var a = Reserve(api.Port);
            apiSettings["Port"] = a;
            settings["Portal"] = new { Port = p };
            settings["Urls"] = string.Join(';', urls);
            (portal, apiUpstream) = ($"127.0.0.1:{p}", $"127.0.0.1:{a}");

            int Reserve(int? configured)
            {
                if (configured is { } port && addresses.Any(x => x.Port == port))
                {
                    return port;
                }

                port = Enumerable.Range(main.Port + 1, 200).First(x => !taken.Contains(x));
                taken.Add(port);
                urls.Add($"http://localhost:{port}");
                return port;
            }
        }

        settings["Api"] = apiSettings;
        var host = main.Host is "localhost" or "*" or "+" or "0.0.0.0" or "[::]" ? "127.0.0.1" : main.Host;
        return new CaddySite(name, $"{host}:{main.Port}", portal, apiUpstream, JsonSerializer.Serialize(settings, Json) + Environment.NewLine);
    }

    /// <summary>
    /// Writes the site for Caddy.
    /// </summary>
    /// <param name="certificate">The certificate file, or null to let Caddy get one from Let's Encrypt.</param>
    /// <param name="key">The certificate's key file.</param>
    /// <returns>The contents of sites\entitleforge.caddy.</returns>
    public string ToCaddyfile(string? certificate, string? key)
    {
        var lines = new List<string> { "# EntitleForge. Written by its setup. After a change, run: Restart-Service caddy", $"{Name} {{" };
        if (certificate is not null && key is not null)
        {
            lines.Add($"\ttls {Quote(certificate)} {Quote(key)}");
        }

        if (PortalUpstream is null)
        {
            lines.Add($"\treverse_proxy {Upstream}");
        }
        else
        {
            lines.Add("\t# Only the customer portal and the API. The staff pages stay on this computer.");
            lines.Add("\tredir / /portal");
            lines.Add($"\treverse_proxy /api/* {ApiUpstream}");
            lines.Add($"\treverse_proxy {PortalUpstream}");
        }

        lines.Add("}");
        return Join(lines);
    }

    /// <summary>
    /// Writes Caddy's main configuration file. It has no sites itself, so that administrators can add theirs.
    /// </summary>
    /// <param name="dataFolder">Where Caddy keeps certificates.</param>
    /// <returns>The contents of the Caddyfile.</returns>
    public static string MainCaddyfile(string dataFolder) => Join(
    [
        "# Written by the setup of EntitleForge. Add your own sites below, or as files in the folder sites.",
        "# After a change, run: Restart-Service caddy",
        "{",
        "\t# Any program on this computer could change Caddy's configuration through its admin API.",
        "\tadmin off",
        "\tpersist_config off",
        $"\tstorage file_system {Quote(dataFolder)}",
        "}",
        "",
        Import
    ]);

    // Caddy takes forward slashes on Windows; a backslash would need escaping.
    private static string Quote(string path) => $"\"{path.Replace('\\', '/')}\"";

    private static string Join(IEnumerable<string> lines) => string.Join('\n', lines) + "\n";
}
