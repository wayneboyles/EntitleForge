---
title: API reference
description: Every public type and member of the EntitleForge libraries.
---

These pages are generated from the XML comments in the source code. Most apps only use a few of the types.

## Types most apps use

| Type | Use it to |
| --- | --- |
| [`LicensingServiceCollectionExtensions`](xref:EntitleForge.Hosting.LicensingServiceCollectionExtensions) | Register licensing with `AddLicensing` |
| [`LicenseService`](xref:EntitleForge.Hosting.LicenseService) | Read the license state, check features, and activate or remove a key |
| [`LicensingEndpointExtensions`](xref:EntitleForge.AspNetCore.LicensingEndpointExtensions) | Protect minimal API endpoints with `RequireFeature` |
| [`LicensedRouter`](xref:EntitleForge.AspNetCore.Components.LicensedRouter) | Route a Blazor app's pages, and lock the ones that need a feature |
| [`FeatureGate`](xref:EntitleForge.AspNetCore.Components.FeatureGate) | Show part of a Blazor page only when a feature is licensed |
| [`RequiresFeatureAttribute`](xref:EntitleForge.AspNetCore.Components.RequiresFeatureAttribute) | Mark a whole Blazor page as needing a feature |
| [`CascadingLicenseState`](xref:EntitleForge.AspNetCore.Components.CascadingLicenseState) | Update components when the license changes. `LicensedRouter` includes it |
| [`LicensingOptions`](xref:EntitleForge.Hosting.LicensingOptions) | Change the settings |

## Namespaces

| Namespace | Contents |
| --- | --- |
| [`EntitleForge.Hosting`](xref:EntitleForge.Hosting) | The license state of a running app, and its registration |
| [`EntitleForge.Hosting.Checks`](xref:EntitleForge.Hosting.Checks) | The client that calls the license server |
| [`EntitleForge.Hosting.Storage`](xref:EntitleForge.Hosting.Storage) | The encrypted license file |
| [`EntitleForge.AspNetCore`](xref:EntitleForge.AspNetCore) | Endpoint protection |
| [`EntitleForge.AspNetCore.Components`](xref:EntitleForge.AspNetCore.Components) | Blazor components |
| [`EntitleForge.Products`](xref:EntitleForge.Products) | The definition of a product and its features |
| [`EntitleForge.Validation`](xref:EntitleForge.Validation) | Checking a key, and the result |
| [`EntitleForge.Keys`](xref:EntitleForge.Keys) | The key format |
| [`EntitleForge.Machines`](xref:EntitleForge.Machines) | Machine IDs |
| [`EntitleForge.Checks`](xref:EntitleForge.Checks) | The signed messages of an online check |
| [`EntitleForge.Signing`](xref:EntitleForge.Signing) | Signing keys, for EntitleForge.Admin and for tests |
