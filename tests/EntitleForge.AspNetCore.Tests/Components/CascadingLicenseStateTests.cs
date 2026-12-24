using System.Reflection;
using EntitleForge.AspNetCore.Components;
using EntitleForge.Hosting;
using EntitleForge.Testing;

namespace EntitleForge.AspNetCore.Tests.Components;

/// <summary>
/// Tests for <see cref="CascadingLicenseState"/>.
/// </summary>
public sealed class CascadingLicenseStateTests : IDisposable
{
    private readonly TestInstallation _installation = new();

    /// <summary>
    /// Disposes the signing key.
    /// </summary>
    public void Dispose() => _installation.Dispose();

    /// <summary>
    /// An open page updates when a license is activated or removed.
    /// </summary>
    [Fact]
    public async Task Content_updates_when_the_license_changes()
    {
        await using var renderer = new ComponentRenderer(_installation.Service);
        Assert.Equal("locked", await renderer.RenderAsync<CascadingLicenseState>(ComponentRenderer.Gate(TestFeature.Reports)));

        _installation.Service.Activate(_installation.Vendor.Issue(TestVendor.CreateLicense(TestFeature.Reports)));
        Assert.Equal("open", await renderer.ReadAsync());

        _installation.Service.Deactivate();
        Assert.Equal("locked", await renderer.ReadAsync());
    }

    /// <summary>
    /// A closed page stops listening. The service lives as long as the app, so otherwise every page ever opened would stay in memory.
    /// </summary>
    [Fact]
    public async Task Disposing_stops_listening_for_changes()
    {
        await using (var renderer = new ComponentRenderer(_installation.Service))
        {
            await renderer.RenderAsync<CascadingLicenseState>(ComponentRenderer.Gate(TestFeature.Reports));
            Assert.NotNull(Subscribers());
        }

        Assert.Null(Subscribers());
    }

    // An event's subscribers can't be read from outside, so this looks at its backing field.
    private object? Subscribers()
    {
        var field = typeof(LicenseService).GetField(nameof(LicenseService.Changed), BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return field.GetValue(_installation.Service);
    }
}
