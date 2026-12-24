using System.Net;
using EntitleForge.AspNetCore.Components;
using EntitleForge.AspNetCore.Tests.Components.Pages;
using EntitleForge.Hosting;
using EntitleForge.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EntitleForge.AspNetCore.Tests.Components;

/// <summary>
/// Tests for <see cref="LicensedRouter"/>.
/// </summary>
public sealed class LicensedRouterTests : IDisposable
{
    private readonly TestInstallation _installation = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Disposes the signing key.
    /// </summary>
    public void Dispose() => _installation.Dispose();

    /// <summary>
    /// A page without a required feature needs no license.
    /// </summary>
    [Fact]
    public async Task A_free_page_is_shown_without_a_license()
    {
        await using var renderer = CreateRenderer("free", LockedPageMode.NotFound);

        Assert.StartsWith("[free page]", await renderer.RenderAsync<ContentOnly>(Router()));
    }

    /// <summary>
    /// An open page follows the license: it opens when the feature is activated and closes when it is removed.
    /// </summary>
    [Fact]
    public async Task A_locked_page_opens_and_closes_with_the_license()
    {
        await using var renderer = CreateRenderer("reports", LockedPageMode.NotFound);
        Assert.Equal("[missing page]", await renderer.RenderAsync<ContentOnly>(Router()));

        Activate(TestFeature.Analytics);
        Assert.Equal("[missing page]", await renderer.ReadAsync());

        Activate(TestFeature.Reports);
        Assert.StartsWith("[reports page]", await renderer.ReadAsync());

        _installation.Service.Deactivate();
        Assert.Equal("[missing page]", await renderer.ReadAsync());
    }

    /// <summary>
    /// With Upsell, the default message names the feature.
    /// </summary>
    [Fact]
    public async Task Upsell_names_the_feature()
    {
        await using var renderer = CreateRenderer("reports", LockedPageMode.Upsell);

        Assert.Equal("[<h1>Reports</h1><p>This feature requires activation.</p>]", await renderer.RenderAsync<ContentOnly>(Router()));
    }

    /// <summary>
    /// An app's own locked content replaces the message, and receives the required feature.
    /// </summary>
    [Fact]
    public async Task Upsell_uses_the_apps_own_content()
    {
        await using var renderer = CreateRenderer("reports", LockedPageMode.Upsell);
        RenderFragment<ulong> locked = feature => b => b.AddContent(0, $"buy {(TestFeature)feature}");

        Assert.Equal("[buy Reports]", await renderer.RenderAsync<ContentOnly>(Router(locked: locked)));
    }

    /// <summary>
    /// An app's own Found content can't open a locked page by accident, because it isn't called for one.
    /// </summary>
    [Fact]
    public async Task Found_is_only_called_for_pages_the_license_allows()
    {
        await using var renderer = CreateRenderer("reports", LockedPageMode.NotFound);
        var calls = 0;
        RenderFragment<RouteData> found = route => b =>
        {
            calls++;
            b.AddContent(0, route.PageType.Name);
        };

        Assert.Equal("[missing page]", await renderer.RenderAsync<ContentOnly>(Router(found: found)));
        Assert.Equal(0, calls);

        Activate(TestFeature.Reports);
        Assert.Equal(nameof(ReportsPage), await renderer.ReadAsync());
    }

    /// <summary>
    /// Over HTTP a locked page has the same status as an address that doesn't exist, and 200 once it is licensed.
    /// </summary>
    [Fact]
    public async Task A_locked_page_returns_404_over_http()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddRazorComponents();
        builder.Services.AddSingleton(_installation.Service);
        await using var app = builder.Build();
        app.UseAntiforgery();
        app.MapRazorComponents<TestApp>();
        await app.StartAsync(Ct);
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };

        using var locked = await http.GetAsync("/reports", Ct);
        Assert.Equal(HttpStatusCode.NotFound, locked.StatusCode);
        Assert.DoesNotContain("reports page", await locked.Content.ReadAsStringAsync(Ct));

        Activate(TestFeature.Reports);
        using var licensed = await http.GetAsync("/reports", Ct);
        Assert.Equal(HttpStatusCode.OK, licensed.StatusCode);
        Assert.Contains("reports page", await licensed.Content.ReadAsStringAsync(Ct));
    }

    private static RenderFragment Router(RenderFragment<RouteData>? found = null, RenderFragment<ulong>? locked = null) => builder =>
    {
        builder.OpenComponent<LicensedRouter>(0);
        builder.AddComponentParameter(1, nameof(LicensedRouter.AppAssembly), typeof(TestApp).Assembly);
        builder.AddComponentParameter(2, nameof(LicensedRouter.DefaultLayout), typeof(TestLayout));
        builder.AddComponentParameter(3, nameof(LicensedRouter.NotFoundPage), typeof(MissingPage));
        builder.AddComponentParameter(4, nameof(LicensedRouter.Found), found);
        builder.AddComponentParameter(5, nameof(LicensedRouter.Locked), locked);
        builder.CloseComponent();
    };

    private ComponentRenderer CreateRenderer(string path, LockedPageMode mode) => new(_installation.Service, services =>
    {
        // Blazor's own services need those of a web app, such as its environment and configuration.
        foreach (var service in WebApplication.CreateSlimBuilder().Services)
        {
            services.Add(service);
        }

        services.AddRazorComponents();
        services.AddSingleton<NavigationManager>(new TestNavigationManager(path));
        services.Configure<LicensingOptions>(o => o.LockedPageMode = mode);
    });

    private void Activate(TestFeature feature) =>
        Assert.True(_installation.Service.Activate(_installation.Vendor.Issue(TestVendor.CreateLicense(feature))).IsValid);
}
