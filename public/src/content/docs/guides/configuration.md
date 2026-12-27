---
title: Configuration
description: The settings in the Licensing section, and their defaults.
---

The defaults suit most apps. To change them, add a `Licensing` section to `appsettings.json`:

```json
{
  "Licensing": {
    "StoragePath": "/srv/acme-ops/license",
    "RevalidateInterval": "00:30:00",
    "ClockSkewTolerance": "1.12:00:00",
    "LockedPageMode": "Upsell"
  }
}
```

| Setting | Default | Meaning |
| --- | --- | --- |
| `StoragePath` | [Depends on the system](storage-and-machine-ids.md) | The folder for the license file |
| `RevalidateInterval` | 1 hour | How often the license is checked again, so that an expiry takes effect without a restart. From 1 second to 1 day |
| `ClockSkewTolerance` | 36 hours | How far the clock may go back before an expiring license, or one checked online, is locked. From 0 to 30 days |
| `LockedPageMode` | `NotFound` | Whether a locked Blazor page looks missing (`NotFound`) or offers an upgrade (`Upsell`) |

Times are written as `hours:minutes:seconds`, with days in front when needed: `1.12:00:00` is a day and a half.

A value outside its range stops the app at startup.

> [!NOTE]
> `LockedPageMode` is used by [`LicensedRouter`](xref:EntitleForge.AspNetCore.Components.LicensedRouter). See the [Blazor router example](../examples/blazor-router.md).

## Other ways to set them

As environment variables, with two underscores:

```bash
Licensing__StoragePath=/srv/acme-ops/license
```

Or in code. These are applied after the configuration, so they win:

```csharp
builder.Services.AddLicensing(ProductLicense.Product, builder.Configuration, options =>
{
    options.LockedPageMode = LockedPageMode.Upsell;
});
```

The interval and grace period of online checks are not here. They come from [ProductLicense.cs](product-license-file.md), so changing the configuration doesn't affect them.
