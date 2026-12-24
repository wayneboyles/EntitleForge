using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace EntitleForge.AspNetCore.Tests.Components;

/// <summary>
/// Renders its content and nothing else, so a component can be tested without license state above it.
/// </summary>
internal sealed class ContentOnly : ComponentBase
{
    /// <summary>
    /// The content.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Renders the content.
    /// </summary>
    /// <param name="builder">The render tree builder.</param>
    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, ChildContent);
}
