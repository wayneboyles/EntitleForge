# EntitleForge.AspNetCore

Lock ASP.NET Core endpoints, Blazor pages and parts of a page by licensed feature. Includes the [`EntitleForge`](https://www.nuget.org/packages/EntitleForge) package, which checks signed license keys on the machine itself.

## Before you start

You need the self-hosted [EntitleForge app](https://github.com/wayneboyles/EntitleForge#quick-start) to define your product and issue keys. Create a product there, then download `ProductLicense.cs` from its **App integration** tab and add it to your app.

## Use it

```csharp
using AcmeOps.Licensing; // the namespace in your ProductLicense.cs
using EntitleForge.AspNetCore;
using EntitleForge.Hosting;

builder.Services.AddLicensing(ProductLicense.Product, builder.Configuration);

// After builder.Build(): returns 403 until a license with this feature is active.
app.MapGet("/api/reports", () => new[] { "Sales", "Stock" })
    .RequireFeature(Feature.Reports);
```

In Blazor, use `[RequiresFeature]` for a page and `<FeatureGate>` for part of one. **`[RequiresFeature]` only works with `LicensedRouter` in your `Routes.razor`.** Blazor's own `Router` ignores it, and the page stays open to everyone.

## More

- [Getting started](https://github.com/wayneboyles/EntitleForge/blob/main/public/src/content/docs/guides/getting-started.md)
- [Gate features](https://github.com/wayneboyles/EntitleForge/blob/main/public/src/content/docs/guides/gate-features.md)
- [Set up LicensedRouter](https://github.com/wayneboyles/EntitleForge/blob/main/public/src/content/docs/examples/blazor-router.md)
- [Report a security problem privately](https://github.com/wayneboyles/EntitleForge/blob/main/SECURITY.md)
