using EntitleForge.AspNetCore.Components;
using EntitleForge.Hosting;
using EntitleForge.Testing;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.HtmlRendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace EntitleForge.AspNetCore.Tests.Components;

/// <summary>
/// Renders a component to HTML with ASP.NET Core's own renderer, and can read the HTML again after it changed.
/// </summary>
/// <param name="license">The license service components can inject.</param>
/// <param name="configure">Adds other services the components need.</param>
internal sealed class ComponentRenderer(LicenseService license, Action<IServiceCollection>? configure = null) : IAsyncDisposable
{
    private readonly ServiceProvider _services = CreateServices(license, configure);
    private HtmlRenderer? _renderer;
    private HtmlRootComponent _root;

    /// <summary>
    /// Creates a feature gate with "open" as its content and "locked" as its alternative.
    /// </summary>
    /// <param name="feature">The gate's feature, or null.</param>
    /// <param name="matchAny">Whether one of several features is enough.</param>
    /// <param name="showLocked">False leaves the alternative out.</param>
    /// <returns>The gate, ready to be rendered.</returns>
    public static RenderFragment Gate(TestFeature? feature, bool matchAny = false, bool showLocked = true) => builder =>
    {
        builder.OpenComponent<FeatureGate>(0);
        builder.AddComponentParameter(1, nameof(FeatureGate.Feature), feature);
        builder.AddComponentParameter(2, nameof(FeatureGate.MatchAny), matchAny);
        builder.AddComponentParameter(3, nameof(FeatureGate.ChildContent), (RenderFragment)(b => b.AddContent(0, "open")));
        if (showLocked)
        {
            builder.AddComponentParameter(4, nameof(FeatureGate.Locked), (RenderFragment)(b => b.AddContent(0, "locked")));
        }

        builder.CloseComponent();
    };

    /// <summary>
    /// Renders a component.
    /// </summary>
    /// <typeparam name="TComponent">The component.</typeparam>
    /// <param name="childContent">Its content.</param>
    /// <returns>The HTML.</returns>
    public async Task<string> RenderAsync<TComponent>(RenderFragment childContent) where TComponent : IComponent
    {
        _renderer = new HtmlRenderer(_services, NullLoggerFactory.Instance);
        await _renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?> { ["ChildContent"] = childContent });
            _root = await _renderer.RenderComponentAsync<TComponent>(parameters);
        });
        return await ReadAsync();
    }

    /// <summary>
    /// Reads the HTML as it is now.
    /// </summary>
    /// <returns>The HTML.</returns>
    public Task<string> ReadAsync() => _renderer!.Dispatcher.InvokeAsync(_root.ToHtmlString);

    /// <summary>
    /// Disposes the rendered components.
    /// </summary>
    /// <returns>A task that completes when they are disposed.</returns>
    public async ValueTask DisposeAsync()
    {
        if (_renderer is not null)
        {
            await _renderer.DisposeAsync();
        }

        await _services.DisposeAsync();
    }

    private static ServiceProvider CreateServices(LicenseService license, Action<IServiceCollection>? configure)
    {
        var services = new ServiceCollection();
        services.AddSingleton(license);
        configure?.Invoke(services);
        return services.BuildServiceProvider();
    }
}
