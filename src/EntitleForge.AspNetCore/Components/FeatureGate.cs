using EntitleForge.Products;
using EntitleForge.Validation;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace EntitleForge.AspNetCore.Components;

/// <summary>
/// Shows its content only when the feature is licensed: <c>&lt;FeatureGate Feature="Feature.Analytics"&gt;…&lt;/FeatureGate&gt;</c>.
/// Use it for premium sections inside free pages. Locked content is never sent to the browser.
/// Needs <see cref="CascadingLicenseState"/> above it.
/// </summary>
public sealed class FeatureGate : ComponentBase
{
    /// <summary>
    /// The current license state, from <see cref="CascadingLicenseState"/>.
    /// </summary>
    [CascadingParameter] public LicenseValidationResult? License { get; set; }

    /// <summary>
    /// A value of the product's Feature enum. No flags (Feature.None) always shows the content; null never does.
    /// </summary>
    [Parameter, EditorRequired] public Enum Feature { get; set; } = null!;

    /// <summary>
    /// The content to show when the feature is licensed.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Optional content to show when the feature is not licensed. By default nothing is shown.
    /// </summary>
    [Parameter] public RenderFragment? Locked { get; set; }

    /// <summary>
    /// When Feature holds several flags: true shows the content if any one is licensed, false (the default) only if all are.
    /// </summary>
    [Parameter] public bool MatchAny { get; set; }

    private bool IsEnabled
    {
        get
        {
            if (Feature is null)
            {
                return false; // left out, or a lookup that found nothing: a mistake must not give the content away
            }

            var mask = FeatureMask.Of(Feature);
            if (mask == 0)
            {
                return true; // Feature.None needs no license, the same as LicenseService.IsEnabled
            }

            return License is { IsValid: true, License: { } l } && (MatchAny ? l.HasAnyFeature(mask) : l.HasAllFeatures(mask));
        }
    }

    /// <summary>
    /// Renders the content, or the locked content, depending on the license.
    /// </summary>
    /// <param name="builder">The render tree builder.</param>
    protected override void BuildRenderTree(RenderTreeBuilder builder) =>
        builder.AddContent(0, IsEnabled ? ChildContent : Locked);
}
