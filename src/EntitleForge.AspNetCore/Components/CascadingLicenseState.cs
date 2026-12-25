using EntitleForge.Hosting;
using EntitleForge.Validation;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace EntitleForge.AspNetCore.Components;

/// <summary>
/// Passes the current <see cref="LicenseValidationResult"/> down as a cascading value and re-renders when a key is
/// activated, removed or expires. Wrap the app's Router in it (Routes.razor), so the menu, <see cref="FeatureGate"/>
/// and the page gate all update at once. <see cref="LicensedRouter"/> already includes it.
/// </summary>
public sealed class CascadingLicenseState : ComponentBase, IDisposable
{
    [Inject] private LicenseService License { get; set; } = null!;

    /// <summary>
    /// The content that receives the license state.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Stops listening for license changes.
    /// </summary>
    public void Dispose() => License.Changed -= OnChanged;

    /// <summary>
    /// Starts listening for license changes.
    /// </summary>
    protected override void OnInitialized() => License.Changed += OnChanged;

    /// <summary>
    /// Renders the child content inside a cascading value holding the license state.
    /// </summary>
    /// <param name="builder">The render tree builder.</param>
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<CascadingValue<LicenseValidationResult>>(0);
        builder.AddComponentParameter(1, nameof(CascadingValue<LicenseValidationResult>.Value), License.Current);
        builder.AddComponentParameter(2, nameof(CascadingValue<LicenseValidationResult>.ChildContent), ChildContent);
        builder.CloseComponent();
    }

    private void OnChanged() => _ = InvokeAsync(StateHasChanged);
}
