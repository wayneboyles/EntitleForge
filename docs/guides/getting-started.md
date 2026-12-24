# Getting started

This guide adds licensing to an ASP.NET Core or Blazor Server app. At the end, the app accepts a license key and locks one endpoint until the right license is active.

You need:

- An app that targets .NET 11.
- A product in EntitleForge.Admin, with at least one feature.

The samples use a made-up product, *Acme Ops*, with the features `Reports` and `Analytics`.

## 1. Reference the libraries

There are two libraries:

| Library | Use it in |
| --- | --- |
| `EntitleForge` | Any .NET app, such as a worker service |
| `EntitleForge.AspNetCore` | ASP.NET Core and Blazor apps. It brings in `EntitleForge` |

Add a project reference to your app's `.csproj`, with the path to your copy of the EntitleForge repository:

```xml
<ItemGroup>
  <ProjectReference Include="..\EntitleForge\src\EntitleForge.AspNetCore\EntitleForge.AspNetCore.csproj" />
</ItemGroup>
```

## 2. Add ProductLicense.cs

In EntitleForge.Admin, open **Products**, choose the product, and open **App integration**. Download `ProductLicense.cs` and add it to your app.

It holds a `Feature` enum with your product's features, and the public keys your app trusts. It contains nothing secret, so it belongs in source control. See [The ProductLicense.cs file](product-license-file.md).

## 3. Register licensing

In `Program.cs`:

```csharp
using AcmeOps.Licensing;
using EntitleForge.Hosting;

builder.Services.AddLicensing(ProductLicense.Product, builder.Configuration);
```

[`AddLicensing`](xref:EntitleForge.Hosting.LicensingServiceCollectionExtensions.AddLicensing*) checks the product definition straight away. A damaged `ProductLicense.cs` stops the app at startup rather than rejecting every key later.

## 4. Lock something

This endpoint returns 403 until a license with the `Reports` feature is active:

```csharp
using EntitleForge.AspNetCore;

app.MapGet("/api/reports", () => new[] { "Sales", "Stock" })
    .RequireFeature(Feature.Reports);
```

## 5. Activate a license

Your customer needs somewhere to enter their key. The [license page example](../examples/license-page.md) is a complete Blazor page that you can copy. The part that matters is one call:

```csharp
var result = await license.ActivateAsync(key);
if (!result.IsValid)
{
    // result.Message explains why, in words you can show to the user.
}
```

Here `license` is the [`LicenseService`](xref:EntitleForge.Hosting.LicenseService) from dependency injection. A valid key is saved and takes effect at once, without a restart. A rejected key changes nothing.

> [!IMPORTANT]
> Only let administrators of the app reach the license page. Anyone who can open it can replace or remove the license.

To try it, issue a license for yourself in EntitleForge.Admin under **Issue license**.

## Next steps

- [Gate features](gate-features.md) in Blazor pages, endpoints and services.
- [Replace the Blazor router](../examples/blazor-router.md) with `LicensedRouter`, which locked pages need.
- [Choose where the license file is kept](storage-and-machine-ids.md) before you deploy.
