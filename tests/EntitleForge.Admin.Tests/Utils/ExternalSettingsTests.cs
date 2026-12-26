using EntitleForge.Admin.Utils;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

namespace EntitleForge.Admin.Tests.Utils;

/// <summary>
/// Tests for <see cref="ExternalSettings"/>, with the settings sources a real app has.
/// </summary>
public sealed class ExternalSettingsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("entitleforge-settings-").FullName;

    /// <summary>
    /// Deletes the test's files.
    /// </summary>
    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>
    /// The file overrides the app's own settings and adds to them, and the command line overrides the file.
    /// </summary>
    [Fact]
    public void The_file_goes_between_the_apps_settings_and_the_command_line()
    {
        var configuration = Load(
            app: """{ "A": "app", "B": "app", "C": "app" }""",
            external: """{ "B": "external", "C": "external" }""",
            "--C=command line");

        Assert.Equal("app", configuration["A"]);
        Assert.Equal("external", configuration["B"]);
        Assert.Equal("command line", configuration["C"]);
    }

    /// <summary>
    /// The app's own appsettings.json can name the file, so that a package needs no environment variable.
    /// </summary>
    [Fact]
    public void The_apps_settings_can_name_the_file()
    {
        File.WriteAllText(Path.Combine(_root, "external.json"), """{ "B": "external" }""");
        File.WriteAllText(Path.Combine(_root, "appsettings.json"), """{ "Admin": { "SettingsFile": "external.json" }, "B": "app" }""");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = _root });

        ExternalSettings.Add(builder.Configuration, _root);

        Assert.Equal("external", builder.Configuration["B"]);
    }

    /// <summary>
    /// A missing file stops the app, rather than letting it start with another data folder.
    /// </summary>
    [Fact]
    public void A_missing_file_is_an_error()
    {
        var error = Assert.Throws<FileNotFoundException>(() => Load(app: "{}", external: null));

        Assert.Contains(ExternalSettings.PathKey, error.Message);
    }

    private ConfigurationManager Load(string app, string? external, params string[] args)
    {
        var path = Path.Combine(_root, "external.json");
        File.WriteAllText(Path.Combine(_root, "appsettings.json"), app);
        if (external is not null)
        {
            File.WriteAllText(path, external);
        }

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = _root,
            Args = [$"--{ExternalSettings.PathKey}={path}", .. args],
        });
        ExternalSettings.Add(builder.Configuration, _root);
        return builder.Configuration;
    }
}
