using EntitleForge.Products;
using EntitleForge.Testing;

namespace EntitleForge.Tests.Products;

/// <summary>
/// Tests for <see cref="FeatureMask"/>.
/// </summary>
public sealed class FeatureMaskTests
{
    /// <summary>
    /// The mask is the enum's value, up to the last bit.
    /// </summary>
    /// <param name="feature">The feature.</param>
    /// <param name="expected">Its bits.</param>
    [Theory]
    [InlineData(TestFeature.None, 0UL)]
    [InlineData(TestFeature.Reports | TestFeature.Analytics, 3UL)]
    [InlineData(TestFeature.Export, 0x8000000000000000UL)]
    public void Of_returns_the_enum_bits(TestFeature feature, ulong expected)
    {
        Assert.Equal(expected, FeatureMask.Of(feature));
        Assert.Equal(expected, FeatureMask.Of((Enum)feature));
        Assert.Equal(expected, new LicensedFeature(feature, "Name").Mask);
    }

    /// <summary>
    /// A missing feature is an error, not "no feature": that would need no license.
    /// </summary>
    [Fact]
    public void Of_refuses_null()
    {
        Assert.Throws<ArgumentNullException>(() => FeatureMask.Of(null!));
    }
}
