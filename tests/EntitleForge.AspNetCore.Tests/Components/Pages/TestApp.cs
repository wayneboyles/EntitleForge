using EntitleForge.AspNetCore.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace EntitleForge.AspNetCore.Tests.Components.Pages;

/// <summary>
/// The root component of an app that only has the router.
/// </summary>
public sealed class TestApp : ComponentBase
{
    /// <summary>
    /// Renders the router.
    /// </summary>
    /// <param name="builder">The render tree builder.</param>
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<LicensedRouter>(0);
        builder.AddComponentParameter(1, nameof(LicensedRouter.AppAssembly), typeof(TestApp).Assembly);
        builder.AddComponentParameter(2, nameof(LicensedRouter.DefaultLayout), typeof(TestLayout));
        builder.AddComponentParameter(3, nameof(LicensedRouter.NotFoundPage), typeof(MissingPage));
        builder.CloseComponent();
    }
}
