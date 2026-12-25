using System.Collections.Concurrent;
using System.Reflection;

using EntitleForge.Products;

namespace EntitleForge.AspNetCore.Components;

/// <summary>
/// Put on a routable page to hide it until a license that includes the feature is active:
/// <c>@attribute [RequiresFeature(Feature.Reports)]</c>, where Feature is the product's generated enum.
/// <see cref="LicensedRouter"/> enforces it, so a page cannot be reached by typing its URL either. Blazor's own router does not:
/// an app that uses that one must check <see cref="For"/> itself.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = true)]
public sealed class RequiresFeatureAttribute : Attribute
{
    private static readonly ConcurrentDictionary<Type, ulong> Cache = new();

    /// <summary>
    /// Marks a page as requiring a feature.
    /// </summary>
    /// <param name="feature">A value of the product's Feature enum. Several flags combined means all of them are required.</param>
    /// <exception cref="ArgumentException"><paramref name="feature"/> is not an enum value.</exception>
    public RequiresFeatureAttribute(object feature)
    {
        if (feature is not Enum e)
        {
            throw new ArgumentException("Pass a value of the product's Feature enum.", nameof(feature));
        }

        Feature = e;
        Mask = FeatureMask.Of(e);
    }

    /// <summary>
    /// The required feature, as a value of the product's Feature enum.
    /// </summary>
    public Enum Feature { get; }

    /// <summary>
    /// The required feature bits.
    /// </summary>
    public ulong Mask { get; }

    /// <summary>
    /// Gets the features a page requires.
    /// </summary>
    /// <param name="pageType">The page's component type.</param>
    /// <returns>The required feature bits, or 0 when the page has no <see cref="RequiresFeatureAttribute"/>.</returns>
    public static ulong For(Type pageType) =>
        Cache.GetOrAdd(pageType, t => t.GetCustomAttribute<RequiresFeatureAttribute>()?.Mask ?? 0);
}
