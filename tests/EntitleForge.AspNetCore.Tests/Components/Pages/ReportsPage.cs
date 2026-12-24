using EntitleForge.AspNetCore.Components;
using EntitleForge.Testing;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace EntitleForge.AspNetCore.Tests.Components.Pages;

/// <summary>
/// A page that needs the Reports feature. Public, because a router only finds public pages.
/// </summary>
[Route("/reports")]
[RequiresFeature(TestFeature.Reports)]
public sealed class ReportsPage : ComponentBase
{
    /// <summary>
    /// Renders the page.
    /// </summary>
    /// <param name="builder">The render tree builder.</param>
    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, "reports page");
}
