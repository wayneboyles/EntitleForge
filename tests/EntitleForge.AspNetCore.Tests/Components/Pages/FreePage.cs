using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace EntitleForge.AspNetCore.Tests.Components.Pages;

/// <summary>
/// A page without a required feature. Public, because a router only finds public pages.
/// </summary>
[Route("/free")]
public sealed class FreePage : ComponentBase
{
    /// <summary>
    /// Renders the page.
    /// </summary>
    /// <param name="builder">The render tree builder.</param>
    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, "free page");
}
