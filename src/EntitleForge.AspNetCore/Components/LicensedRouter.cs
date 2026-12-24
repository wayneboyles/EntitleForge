using System.Reflection;

using EntitleForge.Hosting;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace EntitleForge.AspNetCore.Components;

/// <summary>
/// A router that enforces <see cref="RequiresFeatureAttribute"/>. Use it in Routes.razor in place of Blazor's own
/// <see cref="Router"/>: <c>&lt;LicensedRouter AppAssembly="typeof(Program).Assembly" DefaultLayout="typeof(MainLayout)" /&gt;</c>.
/// A page whose feature is not licensed is never created, and opens or closes at once when the license changes.
/// </summary>
/// <remarks>
/// It includes <see cref="CascadingLicenseState"/>, so <see cref="FeatureGate"/> works in every page and layout below it.
/// <see cref="LicensingOptions.LockedPageMode"/> decides what is shown in place of a locked page.
/// </remarks>
public sealed class LicensedRouter : ComponentBase
{
    [Inject] private LicenseService License { get; set; } = null!;

    [Inject] private IOptions<LicensingOptions> Options { get; set; } = null!;

    // Only set while the server answers an HTTP request (static rendering and prerendering), not in a live circuit.
    [CascadingParameter] private HttpContext? HttpContext { get; set; }

    /// <summary>
    /// The assembly to search for pages.
    /// </summary>
    [Parameter, EditorRequired] public Assembly AppAssembly { get; set; } = null!;

    /// <summary>
    /// More assemblies to search for pages, such as Razor class libraries.
    /// </summary>
    [Parameter] public IEnumerable<Assembly>? AdditionalAssemblies { get; set; }

    /// <summary>
    /// The layout for pages that don't choose one, and for the locked content.
    /// </summary>
    [Parameter] public Type? DefaultLayout { get; set; }

    /// <summary>
    /// The page to show for an unknown address, and for a locked page with <see cref="LockedPageMode.NotFound"/>.
    /// It must have a route of its own, as Blazor's <see cref="Router.NotFoundPage"/> requires.
    /// </summary>
    [Parameter] public Type? NotFoundPage { get; set; }

    /// <summary>
    /// Optional: how to render a page, for example with AuthorizeRouteView. It is only called for pages the license allows.
    /// By default the page is shown in its layout and its first h1 gets the focus.
    /// </summary>
    [Parameter] public RenderFragment<RouteData>? Found { get; set; }

    /// <summary>
    /// Optional content for a locked page with <see cref="LockedPageMode.Upsell"/>, shown in <see cref="DefaultLayout"/>.
    /// Its context is the required feature bits. By default a short "requires activation" message is shown.
    /// </summary>
    [Parameter] public RenderFragment<ulong>? Locked { get; set; }

    /// <summary>
    /// Renders the router below the license state.
    /// </summary>
    /// <param name="builder">The render tree builder.</param>
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<CascadingLicenseState>(0);
        builder.AddComponentParameter(1, nameof(CascadingLicenseState.ChildContent), (RenderFragment)BuildRouter);
        builder.CloseComponent();
    }

    private void BuildRouter(RenderTreeBuilder builder)
    {
        builder.OpenComponent<Router>(0);
        builder.AddComponentParameter(1, nameof(Router.AppAssembly), AppAssembly);
        builder.AddComponentParameter(2, nameof(Router.AdditionalAssemblies), AdditionalAssemblies);
        builder.AddComponentParameter(3, nameof(Router.NotFoundPage), NotFoundPage);
        builder.AddComponentParameter(4, nameof(Router.Found), (RenderFragment<RouteData>)BuildPage);
        builder.CloseComponent();
    }

    private RenderFragment BuildPage(RouteData route) => builder =>
    {
        var required = RequiresFeatureAttribute.For(route.PageType);
        if (License.IsEnabled(required))
        {
            builder.AddContent(0, Found is null ? BuildDefaultPage(route) : Found(route));
        }
        else if (Options.Value.LockedPageMode == LockedPageMode.Upsell)
        {
            builder.AddContent(1, InDefaultLayout(Locked is null ? BuildDefaultLocked(required) : Locked(required)));
        }
        else
        {
            BuildNotFound(builder);
        }
    };

    private RenderFragment BuildDefaultPage(RouteData route) => builder =>
    {
        builder.OpenComponent<RouteView>(0);
        builder.AddComponentParameter(1, nameof(RouteView.RouteData), route);
        builder.AddComponentParameter(2, nameof(RouteView.DefaultLayout), DefaultLayout);
        builder.CloseComponent();

        builder.OpenComponent<FocusOnNavigate>(3);
        builder.AddComponentParameter(4, nameof(FocusOnNavigate.RouteData), route);
        builder.AddComponentParameter(5, nameof(FocusOnNavigate.Selector), "h1");
        builder.CloseComponent();
    };

    private RenderFragment BuildDefaultLocked(ulong required) => builder =>
    {
        builder.OpenElement(0, "h1");
        builder.AddContent(1, License.Product.Describe(required));
        builder.CloseElement();
        builder.OpenElement(2, "p");
        builder.AddContent(3, "This feature requires activation.");
        builder.CloseElement();
    };

    private void BuildNotFound(RenderTreeBuilder builder)
    {
        // The same status as an address that doesn't exist, so the response doesn't give the page away.
        if (HttpContext is { Response.HasStarted: false } context)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
        }

        if (NotFoundPage is not null)
        {
            builder.OpenComponent<RouteView>(2);
            builder.AddComponentParameter(3, nameof(RouteView.RouteData), new RouteData(NotFoundPage, new Dictionary<string, object?>()));
            builder.AddComponentParameter(4, nameof(RouteView.DefaultLayout), DefaultLayout);
            builder.CloseComponent();
        }
        else
        {
            builder.AddContent(5, InDefaultLayout(b => b.AddContent(0, "Not found")));
        }
    }

    private RenderFragment InDefaultLayout(RenderFragment content) => builder =>
    {
        builder.OpenComponent<LayoutView>(0);
        builder.AddComponentParameter(1, nameof(LayoutView.Layout), DefaultLayout);
        builder.AddComponentParameter(2, nameof(LayoutView.ChildContent), content);
        builder.CloseComponent();
    };
}
