using EntitleForge.AspNetCore.Components;
using EntitleForge.Testing;

namespace EntitleForge.AspNetCore.Tests.Components;

/// <summary>
/// Tests for <see cref="RequiresFeatureAttribute"/>.
/// </summary>
public sealed class RequiresFeatureAttributeTests
{
    /// <summary>
    /// The attribute keeps the feature and its bits.
    /// </summary>
    [Fact]
    public void The_attribute_holds_the_feature()
    {
        var attribute = new RequiresFeatureAttribute(TestFeature.Reports | TestFeature.Export);

        Assert.Equal(TestFeature.Reports | TestFeature.Export, attribute.Feature);
        Assert.Equal(0x8000000000000001UL, attribute.Mask);
    }

    /// <summary>
    /// Only enum values are accepted, so a raw number or name can't slip in.
    /// </summary>
    /// <param name="value">The value.</param>
    [Theory]
    [InlineData(1)]
    [InlineData("Reports")]
    [InlineData(null)]
    public void Values_that_are_not_an_enum_are_refused(object? value)
    {
        Assert.Throws<ArgumentException>(() => new RequiresFeatureAttribute(value!));
    }

    /// <summary>
    /// A page's requirement also applies to pages derived from it. A page without one requires nothing.
    /// </summary>
    [Fact]
    public void For_returns_what_a_page_requires()
    {
        Assert.Equal((ulong)TestFeature.Analytics, RequiresFeatureAttribute.For(typeof(LockedPage)));
        Assert.Equal((ulong)TestFeature.Analytics, RequiresFeatureAttribute.For(typeof(DerivedPage)));
        Assert.Equal(0UL, RequiresFeatureAttribute.For(typeof(FreePage)));
    }

    [RequiresFeature(TestFeature.Analytics)]
    private class LockedPage;

    private sealed class DerivedPage : LockedPage;

    private sealed class FreePage;
}
