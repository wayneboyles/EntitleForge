using EntitleForge.Keys;
using EntitleForge.Products;
using EntitleForge.Testing;

namespace EntitleForge.Tests.Keys;

/// <summary>
/// Tests for the feature and expiry rules on <see cref="LicenseData"/>.
/// </summary>
public sealed class LicenseDataTests
{
    /// <summary>
    /// "All" needs every bit, "any" needs one, and an empty mask is never licensed.
    /// </summary>
    /// <param name="mask">The features asked for.</param>
    /// <param name="all">Whether all of them are licensed.</param>
    /// <param name="any">Whether any of them is licensed.</param>
    [Theory]
    [InlineData(TestFeature.Reports, true, true)]
    [InlineData(TestFeature.Reports | TestFeature.Export, true, true)]
    [InlineData(TestFeature.Reports | TestFeature.Analytics, false, true)]
    [InlineData(TestFeature.Analytics, false, false)]
    [InlineData(TestFeature.None, false, false)]
    public void Feature_checks_compare_every_requested_bit(TestFeature mask, bool all, bool any)
    {
        var license = TestVendor.CreateLicense(TestFeature.Reports | TestFeature.Export);

        Assert.Equal(all, license.HasFeature(mask));
        Assert.Equal(any, license.HasAnyFeature(mask));
    }

    /// <summary>
    /// A license for all features also covers bits no feature uses yet.
    /// </summary>
    [Fact]
    public void All_features_includes_features_added_later()
    {
        var license = TestVendor.CreateLicense() with { Features = LicenseData.AllFeatures };

        Assert.True(license.HasAllFeatures(1UL << 40));
    }

    /// <summary>
    /// A license stops at its expiry time, not after it.
    /// </summary>
    [Fact]
    public void IsExpired_is_true_from_the_expiry_time_on()
    {
        var expires = FakeTime.Start.AddDays(30);
        var license = TestVendor.CreateLicense(expires: expires);

        Assert.False(license.IsExpired(expires.AddTicks(-1)));
        Assert.True(license.IsExpired(expires));
    }

    /// <summary>
    /// A license without an expiry never expires.
    /// </summary>
    [Fact]
    public void IsExpired_is_false_without_an_expiry()
    {
        Assert.False(TestVendor.CreateLicense().IsExpired(DateTimeOffset.MaxValue));
    }
}
