using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace EntitleForge.AspNetCore.Tests.Components.Pages;

/// <summary>
/// A layout that puts its content between brackets.
/// </summary>
public sealed class TestLayout : LayoutComponentBase
{
    /// <summary>
    /// Renders the layout.
    /// </summary>
    /// <param name="builder">The render tree builder.</param>
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.AddContent(0, "[");
        builder.AddContent(1, Body);
        builder.AddContent(2, "]");
    }
}
