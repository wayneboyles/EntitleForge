using EntitleForge.AspNetCore.Components;
using EntitleForge.Keys;
using EntitleForge.Testing;
using Microsoft.AspNetCore.Components;

namespace EntitleForge.AspNetCore.Tests.Components;

/// <summary>
/// Tests for <see cref="FeatureGate"/>, below a <see cref="CascadingLicenseState"/> as in an app.
/// </summary>
public sealed class FeatureGateTests : IDisposable
{
    private readonly TestInstallation _installation = new();

    /// <summary>
    /// Disposes the signing key.
    /// </summary>
    public void Dispose() => _installation.Dispose();

    /// <summary>
    /// The gate opens for licensed features: all of them, or any with MatchAny.
    /// </summary>
    /// <param name="feature">The gate's features. Only Reports is licensed.</param>
    /// <param name="matchAny">Whether one of them is enough.</param>
    /// <param name="expected">What is rendered.</param>
    [Theory]
    [InlineData(TestFeature.Reports, false, "open")]
    [InlineData(TestFeature.Analytics, false, "locked")]
    [InlineData(TestFeature.Reports | TestFeature.Analytics, false, "locked")]
    [InlineData(TestFeature.Reports | TestFeature.Analytics, true, "open")]
    [InlineData(TestFeature.Analytics | TestFeature.Export, true, "locked")]
    public async Task The_gate_shows_its_content_when_licensed(TestFeature feature, bool matchAny, string expected)
    {
        _installation.Service.Activate(_installation.Vendor.Issue(TestVendor.CreateLicense(TestFeature.Reports)));

        Assert.Equal(expected, await RenderAsync(ComponentRenderer.Gate(feature, matchAny)));
    }

    /// <summary>
    /// Without a license the content is not in the HTML at all.
    /// </summary>
    [Fact]
    public async Task Locked_content_is_not_rendered()
    {
        Assert.Equal("", await RenderAsync(ComponentRenderer.Gate(TestFeature.Reports, showLocked: false)));
    }

    /// <summary>
    /// Feature.None needs no license, as in LicenseService.IsEnabled and IsAnyEnabled.
    /// </summary>
    /// <param name="matchAny">Whether one of several features is enough.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_gate_for_no_feature_is_always_open(bool matchAny)
    {
        Assert.True(_installation.Service.IsEnabled(TestFeature.None));
        Assert.Equal("open", await RenderAsync(ComponentRenderer.Gate(TestFeature.None, matchAny)));

        _installation.Service.Activate(_installation.Vendor.Issue(TestVendor.CreateLicense()));
        Assert.Equal("open", await RenderAsync(ComponentRenderer.Gate(TestFeature.None, matchAny)));
    }

    /// <summary>
    /// A gate whose feature is missing stays locked, even with a license for everything.
    /// </summary>
    [Fact]
    public async Task A_gate_without_a_feature_is_locked()
    {
        Assert.Equal("locked", await RenderAsync(ComponentRenderer.Gate(null)));

        _installation.Service.Activate(_installation.Vendor.Issue(TestVendor.CreateLicense() with { Features = LicenseData.AllFeatures }));
        Assert.Equal("locked", await RenderAsync(ComponentRenderer.Gate(null)));
    }

    /// <summary>
    /// An expired license opens nothing, although its features are still known.
    /// </summary>
    [Fact]
    public async Task An_expired_license_keeps_the_gate_locked()
    {
        _installation.Service.Activate(_installation.Vendor.Issue(TestVendor.CreateLicense(expires: FakeTime.Start.AddDays(1))));
        _installation.Time.Now = FakeTime.Start.AddDays(2);
        _installation.Service.Refresh();
        Assert.NotNull(_installation.Service.Current.License);

        Assert.Equal("locked", await RenderAsync(ComponentRenderer.Gate(TestFeature.Reports)));
    }

    /// <summary>
    /// A gate without license state above it stays locked rather than open.
    /// </summary>
    [Fact]
    public async Task A_gate_without_license_state_is_locked()
    {
        _installation.Service.Activate(_installation.Vendor.Issue(TestVendor.CreateLicense(TestFeature.Reports)));
        await using var renderer = new ComponentRenderer(_installation.Service);

        Assert.Equal("locked", await renderer.RenderAsync<ContentOnly>(ComponentRenderer.Gate(TestFeature.Reports)));
    }

    private async Task<string> RenderAsync(RenderFragment gate)
    {
        await using var renderer = new ComponentRenderer(_installation.Service);
        return await renderer.RenderAsync<CascadingLicenseState>(gate);
    }
}
