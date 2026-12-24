using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace EntitleForge.AspNetCore.Tests.Components.Pages;

/// <summary>
/// The not-found page. Public, because a router only finds public pages.
/// </summary>
[Route("/missing")]
public sealed class MissingPage : ComponentBase
{
    /// <summary>
    /// Renders the page.
    /// </summary>
    /// <param name="builder">The render tree builder.</param>
    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, "missing page");
}
