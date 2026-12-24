---
_layout: landing
title: Documentation
---

<div class="ef-hero">
  <h1>Licensing for ASP.NET Core and Blazor apps</h1>
  <p>Activate a signed license key, then unlock pages, sections and endpoints by feature. Keys are checked on the machine itself, so your app keeps working without an internet connection.</p>
  <p class="mb-0 mt-4">
    <a class="btn btn-primary btn-lg me-2 mb-2" href="guides/getting-started.md">Get started</a>
    <a class="btn btn-outline-light btn-lg mb-2" href="examples/blazor-router.md">See the examples</a>
  </p>
</div>

## The short version

Register licensing with the file EntitleForge.Admin generates for your product:

```csharp
builder.Services.AddLicensing(ProductLicense.Product, builder.Configuration);
```

Then mark what needs a license:

```razor
<FeatureGate Feature="Feature.Analytics">
    <TrendChart />
</FeatureGate>
```

## Where to go next

<div class="ef-links">
  <a href="guides/how-it-works.md"><strong>How licensing works</strong>What is in a key, and what your app checks.</a>
  <a href="guides/gate-features.md"><strong>Gate features</strong>Pages, sections, endpoints and services.</a>
  <a href="guides/online-checks.md"><strong>Online license checks</strong>Make a revoked license stop working.</a>
  <a href="examples/license-page.md"><strong>License page</strong>A complete page for entering a key.</a>
  <a href="examples/testing.md"><strong>Testing licensed code</strong>Create throwaway keys in your tests.</a>
  <a href="api/index.md"><strong>API reference</strong>Every public type and member.</a>
</div>
