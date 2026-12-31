<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/logo-dark.svg">
  <img src="assets/logo.svg" alt="EntitleForge" width="435">
</picture>

**Licensing for ASP.NET Core and Blazor apps, with a self-hosted admin portal.**

Issue signed license keys, then unlock pages, sections and endpoints by feature.<br>
Keys are checked on the machine itself, so your app keeps working without an internet connection.

[![License](https://img.shields.io/github/license/wayneboyles/EntitleForge?color=4F46E5)](LICENSE)
[![.NET 11](https://img.shields.io/badge/.NET-11-7C3AED?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Version](https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fraw.githubusercontent.com%2Fwayneboyles%2FEntitleForge%2Fmain%2Fsrc%2Fcommon.props&query=%2F%2FVersion&label=version&color=4F46E5)](src/common.props)
[![Platforms](https://img.shields.io/badge/runs%20on-Windows%20%7C%20Linux-7C3AED)](deployment/README.md)
[![Last commit](https://img.shields.io/github/last-commit/wayneboyles/EntitleForge?color=4F46E5)](https://github.com/wayneboyles/EntitleForge/commits/main)
[![Open issues](https://img.shields.io/github/issues/wayneboyles/EntitleForge?color=7C3AED)](https://github.com/wayneboyles/EntitleForge/issues)

[Quick start](#quick-start) · [Examples](#examples) · [Screenshots](#screenshots) · [Documentation](#documentation) · [Security](#security)

</div>

![The Admin dashboard, with products, license counts and recently issued licenses](assets/screenshots/dashboard.png)

## What you get

- **Signed license keys.** Keys are signed with ECDSA P-256. Your app only holds the public key, so it can check keys but never create them.
- **Feature gates.** Lock minimal API endpoints, Blazor pages, parts of a page, or the services behind them.
- **Limits per edition.** Allow 10 checks in Standard and 50 in Pro, and read the number in your app.
- **Offline by default.** Turn on online checks for a product when you want a revoked license to stop working in installed apps.
- **Machine-bound licenses.** Tie a key to one machine. Enter its ID yourself, or let the customer register it.
- **Admin portal.** Manage products, features, editions, customers, licenses, signing keys and users, with three roles.
- **Customer portal.** Customers sign in with an emailed code to get their keys and register machines.
- **REST API.** Issue, find and revoke licenses from a web store, with scoped API keys.

## How it works

```mermaid
flowchart LR
    A[EntitleForge<br/>private key] -- license key --> C[Customer]
    A -- ProductLicense.cs<br/>public key --> D[Your app]
    C -- enters the key --> D
    D -. online check, optional .-> A
```

| Project | What it is |
| --- | --- |
| [`EntitleForge`](src/EntitleForge) | Core library for any .NET app: key format, validation, activation, online checks |
| [`EntitleForge.AspNetCore`](src/EntitleForge.AspNetCore) | Feature gates for ASP.NET Core and Blazor. It brings in `EntitleForge` |
| [`EntitleForge.Admin`](src/EntitleForge.Admin) | Blazor Server app with the admin portal, customer portal and REST API. Uses SQLite |

## Quick start

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download). The commands are for PowerShell.

### 1. Run the Admin app

```powershell
git clone https://github.com/wayneboyles/EntitleForge.git
cd EntitleForge
$env:Admin__DataPath = "$HOME\EntitleForgeData"
dotnet run --project src/EntitleForge.Admin
```

Open <http://localhost:7080/Account/Setup> and create the first Administrator. The page asks for the setup code in `entitleforge-setup.txt`, in the data folder.

> [!IMPORTANT]
> The data folder holds the database and the keys that decrypt your signing keys. Back it up, and keep it out of source control.

### 2. Create a product

1. Choose **Products**, then **New product**, and list its features. A signing key and a *Full* edition are created for you.
2. Open the product's **App integration** tab and download `ProductLicense.cs`. It contains only public keys, so it is safe to commit.

### 3. Connect your app

In your app's project folder, install the NuGet package for your type of app:

| Your app | Command |
| --- | --- |
| ASP.NET Core or Blazor | `dotnet add package EntitleForge.AspNetCore` |
| Any other .NET app, such as a worker service | `dotnet add package EntitleForge` |

`EntitleForge.AspNetCore` includes `EntitleForge`, so you only need one of them.

Then add `ProductLicense.cs` to the project and register it in `Program.cs`:

```csharp
using AcmeOps.Licensing; // the namespace in your ProductLicense.cs
using EntitleForge.Hosting;

builder.Services.AddLicensing(ProductLicense.Product, builder.Configuration);
```

The [getting started guide](public/src/content/docs/guides/getting-started.md) covers each step in more detail.

## Examples

These use a made-up product, *Acme Ops*, with the features `Reports` and `Analytics`.

### Lock an endpoint

```csharp
using EntitleForge.AspNetCore;

app.MapGet("/api/reports", () => new[] { "Sales", "Stock" })
    .RequireFeature(Feature.Reports);
```

Without the feature, the caller gets a 403:

```json
{
  "title": "Feature not licensed",
  "status": 403,
  "detail": "'Reports' requires an activated license."
}
```

### Lock a Blazor page, or part of one

```razor
@page "/reports"
@attribute [RequiresFeature(Feature.Reports)]

<h1>Reports</h1>

<FeatureGate Feature="Feature.Analytics">
    <ChildContent>
        <p>Your trends for this week…</p>
    </ChildContent>
    <Locked>
        <p>Trends are part of the Pro edition.</p>
    </Locked>
</FeatureGate>
```

> [!IMPORTANT]
> `[RequiresFeature]` only works with `LicensedRouter` in your `Routes.razor`. Blazor's own router ignores it. See the [Blazor router example](public/src/content/docs/examples/blazor-router.md).

### Check in a service

`license` is the `LicenseService` from dependency injection:

```csharp
license.EnsureEnabled(Feature.Reports); // throws FeatureNotLicensedException

var days = license.IsEnabled(Feature.Analytics) ? 365 : 30;
```

### Read a limit

Limits are numbers that each edition can set, such as `MaxChecks`:

```csharp
if (checkCount >= license.GetLimit(Limit.MaxChecks))
{
    // The customer has used all the checks their edition allows.
}
```

See the [limits guide](public/src/content/docs/guides/limits.md).

### Activate a key

```csharp
var result = await license.ActivateAsync(key);
if (!result.IsValid)
{
    // result.Message explains why, in words you can show to the user.
}
```

A valid key takes effect at once, without a restart. The [license page example](public/src/content/docs/examples/license-page.md) is a complete Blazor page to copy.

### Issue a license from your web store

Create a key under **API keys** in the Admin app, then call the API from your server:

```bash
curl -X POST https://licensing.example.com/api/v1/licenses \
  -H "Authorization: Bearer $ENTITLEFORGE_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{
    "product": "acme-ops",
    "edition": "Pro",
    "customer": { "name": "Northwind Traders", "email": "it@northwind.example" },
    "validDays": 365,
    "externalReference": "order-1042-line-1"
  }'
```

The response includes the signed `key`. Retries are safe: the same `externalReference` returns the license that was already issued.

More examples: [minimal API](public/src/content/docs/examples/minimal-api.md), [worker service](public/src/content/docs/examples/worker-service.md) and [testing](public/src/content/docs/examples/testing.md).

## Screenshots

All names and keys shown are demo data.

| Issue a license | License details |
| --- | --- |
| ![The form for issuing a license, with product, customer, edition, machine and expiry](assets/screenshots/issue-license.png) | ![A license with its key, details, and the revoke and replace actions](assets/screenshots/license.png) |
| **Product features** | **App integration** |
| ![The features of a product, each with its bit, key, name and description](assets/screenshots/product-features.png) | ![The generated ProductLicense.cs file, next to the steps for connecting an app](assets/screenshots/app-integration.png) |

### Customer portal

![The customer portal, where a customer registers a machine and copies a license key](assets/screenshots/customer-portal.png)

## Run it on a server

EntitleForge runs as a Windows Service, from a `.deb` or `.rpm` package on Linux, or in Docker. The [server guide](deployment/README.md) covers installing, HTTPS, backups and moving to another server.

> [!WARNING]
> Behind a reverse proxy, set `Api:KnownProxies` first. Without it, the app can't reliably tell visitors from local requests. See [Make it reachable from other machines](deployment/README.md#make-it-reachable-from-other-machines).

## Documentation

| Topic | |
| --- | --- |
| Basics | [Getting started](public/src/content/docs/guides/getting-started.md) · [How licensing works](public/src/content/docs/guides/how-it-works.md) · [Gate features](public/src/content/docs/guides/gate-features.md) |
| Reference | [Configuration](public/src/content/docs/guides/configuration.md) · [ProductLicense.cs](public/src/content/docs/guides/product-license-file.md) · [License statuses](public/src/content/docs/guides/license-statuses.md) |
| Going further | [Online checks](public/src/content/docs/guides/online-checks.md) · [Storage and machine IDs](public/src/content/docs/guides/storage-and-machine-ids.md) |

The website in [`public`](public/README.md) holds all of this, with search and the API reference.

## Build and test

```powershell
dotnet build EntitleForge.slnx
dotnet test EntitleForge.slnx
```

Found a bug or have an idea? [Open an issue](https://github.com/wayneboyles/EntitleForge/issues). Never put license keys or customer details in one.

## Security

**Please don't report vulnerabilities in public issues.** [SECURITY.md](SECURITY.md) explains how to report one privately.

Like any licensing library, EntitleForge can't stop someone from modifying an app on a computer they control. See [What it can't prevent](public/src/content/docs/guides/how-it-works.md#what-it-cant-prevent).

## License

EntitleForge is licensed under the [Apache License 2.0](LICENSE). The Admin app includes [Tabler](https://tabler.io/), under [its own license](src/EntitleForge.Admin/wwwroot/lib/tabler/LICENSE).
