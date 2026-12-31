---
title: The ProductLicense.cs file
description: The generated file that connects your app to its product, and how to replace a signing key.
---

EntitleForge.Admin generates this file for each product, under **Products**, **App integration**. It connects your app to the product.

```csharp
#nullable enable
using EntitleForge.Products;

namespace AcmeOps.Licensing;

/// <summary>
/// Licensable features of Acme Ops. Each value is a fixed bit in the license key.
/// </summary>
[Flags]
public enum Feature : ulong
{
    /// <summary>
    /// No features.
    /// </summary>
    None = 0,
    /// <summary>
    /// Scheduled and exported reports.
    /// </summary>
    Reports = 1UL << 0,
    /// <summary>
    /// Trends and forecasts.
    /// </summary>
    Analytics = 1UL << 1,
    /// <summary>
    /// Every bit, including features added later.
    /// </summary>
    All = ulong.MaxValue,
}

/// <summary>
/// License settings for Acme Ops. Pass <see cref="Product"/> to <c>builder.Services.AddLicensing(...)</c>.
/// </summary>
public static class ProductLicense
{
    /// <summary>
    /// The definition of Acme Ops: its id, code, trusted public keys, editions and features.
    /// </summary>
    public static LicensedProduct Product { get; } = new()
    {
        ProductId = 1,
        Name = "Acme Ops",
        // Makes this product's Machine ID differ from other products' on the same machine, and names its license folder.
        Code = "acme-ops",
        // Public keys of the signing keys this build accepts, by key id.
        TrustedKeys = new Dictionary<byte, byte[]>
        {
            [1] = Convert.FromBase64String("MFkwEwYHKoZIzj0CAQYI…"), // Production 2026
        },
        Editions = new Dictionary<byte, string>
        {
            [1] = "Standard",
            [2] = "Pro",
        },
        Features =
        [
            new(Feature.Reports, "Reports", "Scheduled and exported reports."),
            new(Feature.Analytics, "Analytics", "Trends and forecasts."),
        ],
    };
}
```

The public key is shortened here. When the product has [limits](limits.md), the file also has a `Limit` enum and their values. When it uses online checks, there is an `OnlineCheck` section.

> [!IMPORTANT]
> Don't edit the file by hand. Change the product in EntitleForge.Admin, then download it again.

## When to download it again

- You added, renamed or retired a feature, a limit or an edition.
- You changed the value of a limit.
- You added a signing key, or stopped trusting one.
- You changed the online check settings.

The new file takes effect when you ship a build that contains it. Installed copies keep using the one they were built with.

## Features

Each feature is one bit in the key, and that bit is permanent. A retired feature stays in the enum, marked `[Obsolete]`, so the compiler shows you where it is still used.

`Feature.All` has every bit set. A license issued for all features also unlocks the ones you add later.

## Replace a signing key

An app only accepts keys signed by a signing key it trusts, so the order matters:

1. In EntitleForge.Admin, create the new signing key and back it up.
2. Download `ProductLicense.cs` again, and ship a build with it.
3. Once your customers have that build, make the new key active. New licenses are now signed with it.
4. Keep the old key trusted for as long as licenses signed with it should work.

If you make the new key active too early, customers with an older build see `UnknownSigningKey` for new licenses.

## What must never be in it

Only public keys belong in this file. A private signing key, or a backup of one, would let anyone who has your app create licenses. `AddLicensing` refuses to start when an entry isn't a public key, but by then the private key is already in your source code. If that happens, treat the key as leaked and replace it.
