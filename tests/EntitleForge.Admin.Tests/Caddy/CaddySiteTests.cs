using EntitleForge.Admin.Api;
using EntitleForge.Admin.Caddy;
using EntitleForge.Admin.Utils;

using Microsoft.Extensions.Configuration;

namespace EntitleForge.Admin.Tests.Caddy;

/// <summary>
/// Tests for what setup writes when it puts Caddy in front of EntitleForge. Installing Caddy itself is tested by scripts/test-msi.ps1.
/// </summary>
public class CaddySiteTests
{
    private const string Name = "licensing.example.com";

    /// <summary>
    /// Only the name gets through, because it is written into the Caddyfile.
    /// </summary>
    /// <param name="name">What was typed.</param>
    /// <param name="ownCertificate">Whether Let's Encrypt isn't needed.</param>
    /// <param name="valid">Whether it is accepted.</param>
    [Theory]
    [InlineData(Name, false, true)]
    [InlineData("xn--bcher-kva.example", false, true)]
    [InlineData("server.corp.local", true, true)]
    [InlineData("server", true, true)]
    [InlineData("server.corp.local", false, false)]
    [InlineData("server", false, false)]
    [InlineData("", true, false)]
    [InlineData(null, true, false)]
    [InlineData("https://" + Name, true, false)]
    [InlineData(Name + ":443", true, false)]
    [InlineData("192.0.2.1", true, false)]
    [InlineData("*.example.com", true, false)]
    [InlineData("-a.example.com", true, false)]
    [InlineData("a..example.com", true, false)]
    [InlineData(Name + " {", true, false)]
    [InlineData(Name + "\nevil", true, false)]
    [InlineData("a\"b.example.com", true, false)]
    public void Only_a_usable_name_is_accepted(string? name, bool ownCertificate, bool valid) =>
        Assert.Equal(valid, PublicName.FindProblem(name, ownCertificate) is null);

    /// <summary>
    /// Unless asked for, the staff pages are not public: visitors reach ports that only serve the portal or the API.
    /// </summary>
    [Fact]
    public void By_default_only_the_portal_and_the_api_are_public()
    {
        var site = CaddySite.Create(Name, staffPages: false, Settings(), portsInUse: [7081]);

        // 7081 is taken by another program.
        Assert.Equal(("127.0.0.1:7082", "127.0.0.1:7083"), (site.PortalUpstream, site.ApiUpstream));
        Assert.DoesNotContain("7080", site.ToCaddyfile(null, null));

        var settings = Settings(caddy: site.Settings);
        Assert.Equal("http://localhost:7080;http://localhost:7082;http://localhost:7083", settings["Urls"]);
        Assert.Equal(("7082", "7083"), (settings["Portal:Port"], settings["Api:Port"]));
        Assert.Equal($"https://{Name}", settings["Api:PublicUrl"]);
        Assert.Equal($"https://{Name}", settings[CaddySite.PublicUrlKey]);
    }

    /// <summary>
    /// With the staff pages public, everything goes to the normal port, and no other port is opened.
    /// </summary>
    [Fact]
    public void The_staff_pages_can_be_public()
    {
        var site = CaddySite.Create("Licensing.Example.com", staffPages: true, Settings(), portsInUse: []);

        Assert.Equal($"{Name} {{\n\treverse_proxy 127.0.0.1:7080\n}}\n", WithoutComments(site.ToCaddyfile(null, null)));
        Assert.Null(Settings(caddy: site.Settings)["Portal:Port"]);
        Assert.Equal("http://localhost:7080", Settings(caddy: site.Settings)["Urls"]);
    }

    /// <summary>
    /// Ports and addresses the administrator already set are used as they are.
    /// </summary>
    [Fact]
    public void Existing_settings_are_kept()
    {
        const string Own = """
            {
              // Comments are allowed.
              "Urls": "http://localhost:9001;http://localhost:9000",
              "Portal": { "Port": 9001 },
              "Api": { "PublicUrl": "https://api.example.com", "KnownProxies": [ "192.0.2.10" ] }
            }
            """;

        var site = CaddySite.Create(Name, staffPages: false, Settings(Own), portsInUse: []);
        var settings = Settings(Own, site.Settings);

        Assert.Equal(("127.0.0.1:9001", "127.0.0.1:9002"), (site.PortalUpstream, site.ApiUpstream));
        Assert.Equal("http://localhost:9001;http://localhost:9000;http://localhost:9002", settings["Urls"]);
        var api = settings.GetSection("Api").Get<ApiOptions>()!;
        Assert.Equal("https://api.example.com", api.PublicUrl);
        Assert.Equal(["127.0.0.1", "192.0.2.10", "::1"], api.KnownProxies.Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// Setting up another name replaces the first one everywhere, and keeps the ports.
    /// </summary>
    [Fact]
    public void The_name_can_change()
    {
        var first = CaddySite.Create(Name, staffPages: false, Settings(), portsInUse: []);

        var second = CaddySite.Create("new.example.com", staffPages: false, Settings(caddy: first.Settings), portsInUse: []);

        Assert.Equal(first.Settings.Replace(Name, "new.example.com"), second.Settings);
    }

    /// <summary>
    /// The administrator's own certificate is named with forward slashes, in quotes.
    /// </summary>
    [Fact]
    public void An_own_certificate_is_used()
    {
        var site = CaddySite.Create(Name, staffPages: true, Settings(), portsInUse: []);

        Assert.Contains("\ttls \"C:/Program Data/a.crt\" \"C:/Program Data/a.key\"\n", site.ToCaddyfile(@"C:\Program Data\a.crt", @"C:\Program Data\a.key"));
    }

    /// <summary>
    /// Other programs on the server must not be able to reconfigure Caddy.
    /// </summary>
    [Fact]
    public void The_admin_api_is_off() => Assert.Contains("\tadmin off\n", CaddySite.MainCaddyfile(@"C:\ProgramData\Caddy"));

    // The same order as in Program.cs, with the settings file of the installer.
    private static ConfigurationManager Settings(string own = """{ "Api": { "PublicUrl": null, "KnownProxies": [] } }""", string? caddy = null)
    {
        var folder = Directory.CreateTempSubdirectory("entitleforge-caddy-");
        try
        {
            var configuration = new ConfigurationManager();
            Add("appsettings.json", """{ "Urls": "http://localhost:7080" }""");
            Add("appsettings.Production.json", own);
            if (caddy is not null)
            {
                File.WriteAllText(Path.Combine(folder.FullName, CaddySite.SettingsFile), caddy);
            }

            ExternalSettings.AddCaddy(configuration, folder.FullName);
            return configuration;

            void Add(string name, string json)
            {
                var path = Path.Combine(folder.FullName, name);
                File.WriteAllText(path, json);
                configuration.AddJsonFile(path);
            }
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static string WithoutComments(string caddyfile) =>
        string.Join('\n', caddyfile.Split('\n').Where(l => !l.TrimStart().StartsWith('#')));
}
