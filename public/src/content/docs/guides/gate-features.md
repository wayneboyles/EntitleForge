---
title: Gate features
description: Lock endpoints, services, Blazor pages and parts of a page by feature.
---

Hiding a button doesn't protect what is behind it. Lock a feature where the work happens, on the server, and use the page only to show or hide things.

| To lock | Use |
| --- | --- |
| A minimal API endpoint, or a group | `.RequireFeature(...)` |
| Work in a service, controller or button click | `license.EnsureEnabled(...)` |
| A whole Blazor page | `[RequiresFeature(...)]` |
| Part of a Blazor page | `<FeatureGate>` |

`Feature` is the enum in your [ProductLicense.cs](product-license-file.md).

## Endpoints

```csharp
using EntitleForge.AspNetCore;

var reports = app.MapGroup("/api/reports").RequireFeature(Feature.Reports);
reports.MapGet("/", (ReportService service) => service.List());
reports.MapGet("/trends", () => "Trends").RequireFeature(Feature.Analytics);
```

Without the feature, the caller gets a 403 with a problem details body. The second endpoint needs both features, because it is also in the group.

## Services

[`EnsureEnabled`](xref:EntitleForge.Hosting.LicenseService.EnsureEnabled*) throws a [`FeatureNotLicensedException`](xref:EntitleForge.Hosting.FeatureNotLicensedException) when the feature isn't licensed. Every caller of the service is then covered:

```csharp
/// <summary>
/// Creates reports. Needs a license that includes <see cref="Feature.Reports"/>.
/// </summary>
/// <param name="license">The app's license state.</param>
public sealed class ReportService(LicenseService license)
{
    /// <summary>
    /// Lists the available reports.
    /// </summary>
    /// <returns>The report names.</returns>
    /// <exception cref="FeatureNotLicensedException">The Reports feature is not licensed.</exception>
    public IReadOnlyList<string> List()
    {
        license.EnsureEnabled(Feature.Reports);
        return ["Sales", "Stock"];
    }
}
```

The [minimal API example](../examples/minimal-api.md) turns the exception into a 403.

To choose rather than fail, use [`IsEnabled`](xref:EntitleForge.Hosting.LicenseService.IsEnabled*):

```csharp
var limit = license.IsEnabled(Feature.Analytics) ? 365 : 30;
```

To allow a number that depends on the edition, use a [limit](limits.md).

## Blazor pages

```razor
@page "/reports"
@attribute [RequiresFeature(Feature.Reports)]
```

> [!IMPORTANT]
> The attribute only works with [`LicensedRouter`](xref:EntitleForge.AspNetCore.Components.LicensedRouter) in your `Routes.razor`. Blazor's own `Router` ignores it, and the page stays open to everyone. See the [Blazor router example](../examples/blazor-router.md).

## Parts of a page

```razor
<FeatureGate Feature="Feature.Analytics">
    <ChildContent>
        <p>Your trends for this week…</p>
    </ChildContent>
    <Locked>
        <p>Trends are part of the Pro edition.</p>
    </Locked>
</FeatureGate>
```

`Locked` is optional. Without it, nothing is shown. Locked content is never sent to the browser.

[`FeatureGate`](xref:EntitleForge.AspNetCore.Components.FeatureGate) needs [`CascadingLicenseState`](xref:EntitleForge.AspNetCore.Components.CascadingLicenseState) above it. `LicensedRouter` includes it. If it is missing, the content stays locked.

> [!NOTE]
> Cascading values don't cross from a static page into an interactive component. If your app sets the render mode per page or component, also put a `<CascadingLicenseState>` inside the interactive component.

A page that is already open can outlive its license. When a click does something valuable, call `EnsureEnabled` in the method that does the work.

## Several features at once

| Check | Meaning |
| --- | --- |
| `Feature.Reports \| Feature.Analytics` | All of them are needed |
| `<FeatureGate ... MatchAny="true">` | Any one of them is enough |
| `Feature.None` | Always enabled, even without a license |
| `Feature.All` | Only enabled for a license that has *every* feature, including future ones |

To ask "is there any valid license?", use [`IsLicensed`](xref:EntitleForge.Hosting.LicenseService.IsLicensed), not `Feature.All`.

## Don't check the license contents directly

> [!WARNING]
> `Current.License` is also filled in for an expired or revoked license, so that you can show its details. A check such as `Current.License.HasFeature(Feature.Reports)` would still say yes. Always use `IsEnabled` or `EnsureEnabled`, which check the status too.
