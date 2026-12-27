---
title: Blazor router with locked pages
description: Replace Blazor's router so that pages without a license can't be opened.
---

[`LicensedRouter`](xref:EntitleForge.AspNetCore.Components.LicensedRouter) replaces Blazor's own router and enforces `[RequiresFeature]`. A locked page is never created, so nothing on it runs, and it can't be reached by typing its address.

## 1. Add the namespaces

In `_Imports.razor`, with your own product's namespace:

```razor
@using AcmeOps.Licensing
@using EntitleForge.AspNetCore.Components
@using EntitleForge.Hosting
```

## 2. Replace the router

Replace the contents of `Routes.razor`:

```razor
<LicensedRouter AppAssembly="typeof(Program).Assembly"
                DefaultLayout="typeof(MainLayout)"
                NotFoundPage="typeof(NotFound)" />
```

`NotFound` is your app's own not-found page. It needs a `@page` address of its own.

You don't need `<CascadingLicenseState>`. The router includes it, so `<FeatureGate>` works in every page and in the layout.

## 3. Show the not-found page

In `Program.cs`, make sure this line is there. New Blazor projects already have it. Use the address of your own not-found page:

```csharp
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
```

A locked page answers with status 404, the same as an address that doesn't exist. Without this line, Blazor sends an empty page for both.

## 4. Lock a page

```razor
@page "/reports"
@attribute [RequiresFeature(Feature.Reports)]

<h1>Reports</h1>
```

An open page follows the license. It opens as soon as a key is accepted, and closes when the license expires.

## Hide it from the menu

```razor
<nav>
    <a href="">Home</a>
    <FeatureGate Feature="Feature.Reports">
        <a href="reports">Reports</a>
    </FeatureGate>
    <a href="license">License</a>
</nav>
```

> [!IMPORTANT]
> This locks pages, not data. Protect the services and endpoints behind a page too. See [Gate features](../guides/gate-features.md).

## Offer an upgrade instead

To show that the feature exists, set `LockedPageMode` to `Upsell` in the [configuration](../guides/configuration.md):

```json
{
  "Licensing": {
    "LockedPageMode": "Upsell"
  }
}
```

A locked page then shows the feature's name and "This feature requires activation.", with status 200. To show something of your own, add `<Locked>`. It receives the required feature:

```razor
<LicensedRouter AppAssembly="typeof(Program).Assembly"
                DefaultLayout="typeof(MainLayout)"
                NotFoundPage="typeof(NotFound)">
    <Locked Context="feature">
        <FeatureLocked Feature="feature" />
    </Locked>
</LicensedRouter>
```

This is `FeatureLocked.razor`:

```razor
@inject LicenseService License

<div class="card">
    <div class="card-body">
        <h1 class="card-title">@License.Product.Describe(Feature)</h1>
        <p>This feature is not included in your current license.</p>
        <a class="btn btn-primary" href="license">Enter a license key</a>
    </div>
</div>

@code {
    /// <summary>
    /// The feature bits the page requires.
    /// </summary>
    [Parameter, EditorRequired] public ulong Feature { get; set; }
}
```

`<Locked>` is only used with `Upsell`.

## Pages that need a sign-in

If your app uses `[Authorize]` on pages, keep `AuthorizeRouteView` by adding `<Found>`:

```razor
@using Microsoft.AspNetCore.Components.Authorization

<LicensedRouter AppAssembly="typeof(Program).Assembly"
                DefaultLayout="typeof(MainLayout)"
                NotFoundPage="typeof(NotFound)">
    <Found Context="routeData">
        <AuthorizeRouteView RouteData="routeData" DefaultLayout="typeof(MainLayout)" />
        <FocusOnNavigate RouteData="routeData" Selector="h1" />
    </Found>
</LicensedRouter>
```

`<Found>` is only called for pages the license allows, so it can't open a locked page by mistake.

> [!WARNING]
> Don't leave out `<Found>` when you use `[Authorize]`. Without `AuthorizeRouteView`, moving between pages in an interactive app doesn't check who is signed in.

## Pages in other assemblies

```razor
<LicensedRouter AppAssembly="typeof(Program).Assembly"
                AdditionalAssemblies="[typeof(SharedPage).Assembly]"
                DefaultLayout="typeof(MainLayout)"
                NotFoundPage="typeof(NotFound)" />
```

Also add them to `MapRazorComponents` with `AddAdditionalAssemblies`, as with Blazor's own router.
