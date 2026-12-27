---
title: Testing licensed code
description: Create throwaway license keys in your tests, without your real signing keys.
---

Tests need license keys, but should never use your real signing keys. Create a throwaway signing key instead, and a test product that trusts it.

> [!CAUTION]
> Don't put a real private signing key, or a backup of one, in a test project.

## TestLicensing.cs

```csharp
using System.Security.Cryptography;
using EntitleForge.Keys;
using EntitleForge.Products;
using EntitleForge.Signing;

namespace AcmeOps.Tests;

/// <summary>
/// A throwaway copy of the product, signed with a key that only exists while the tests run.
/// </summary>
internal sealed class TestLicensing : IDisposable
{
    private readonly ECDsa _signingKey = SigningKeyUtil.Generate();

    /// <summary>
    /// Creates the test product. It trusts only this instance's own signing key.
    /// </summary>
    public TestLicensing()
    {
        Product = new LicensedProduct
        {
            ProductId = 1,
            Name = "Acme Ops (tests)",
            Code = "acme-ops-tests",
            TrustedKeys = new Dictionary<byte, byte[]> { [1] = SigningKeyUtil.ExportPublic(_signingKey) },
        };
    }

    /// <summary>
    /// The product to pass to <c>AddLicensing</c>.
    /// </summary>
    public LicensedProduct Product { get; }

    /// <summary>
    /// Creates a signed key for the test product.
    /// </summary>
    /// <param name="features">The features to include.</param>
    /// <param name="expiresUtc">When the key expires, or null for never.</param>
    /// <returns>The license key text.</returns>
    public string CreateKey(Enum features, DateTimeOffset? expiresUtc = null)
    {
        var license = new LicenseData
        {
            ProductId = Product.ProductId,
            KeyId = 1,
            LicenseId = Guid.NewGuid(),
            IssuedUtc = DateTimeOffset.UtcNow,
            ExpiresUtc = expiresUtc,
            Features = FeatureMask.Of(features),
            CustomerName = "Test customer",
        };
        return LicenseKeyCodec.Encode(license, _signingKey);
    }

    /// <summary>
    /// Destroys the signing key.
    /// </summary>
    public void Dispose() => _signingKey.Dispose();
}
```

## MemoryLicenseStore.cs

This keeps the license in memory. Without it, tests would write to the real license folder of the machine:

```csharp
using EntitleForge.Hosting.Storage;

namespace AcmeOps.Tests;

/// <summary>
/// Keeps the license in memory, so tests never touch the real license file.
/// </summary>
internal sealed class MemoryLicenseStore : ILicenseStore
{
    private StoredLicense? _stored;

    /// <summary>
    /// Always "memory".
    /// </summary>
    public string Location => "memory";

    /// <summary>
    /// Always "none".
    /// </summary>
    public string Protection => "none";

    /// <summary>
    /// Reads the stored license.
    /// </summary>
    /// <returns>The stored license, or null.</returns>
    public StoredLicense? Load() => _stored;

    /// <summary>
    /// Replaces the stored license.
    /// </summary>
    /// <param name="license">The license to store.</param>
    public void Save(StoredLicense license) => _stored = license;

    /// <summary>
    /// Forgets the stored license.
    /// </summary>
    public void Delete() => _stored = null;
}
```

## A test

With xUnit:

```csharp
[Fact]
public async Task Reports_are_enabled_by_a_license_that_includes_them()
{
    using var licensing = new TestLicensing();
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddLicensing(licensing.Product);
    // Register replacements after AddLicensing: the last registration wins.
    services.AddSingleton<ILicenseStore, MemoryLicenseStore>();
    await using var provider = services.BuildServiceProvider();

    var license = provider.GetRequiredService<LicenseService>();
    var result = await license.ActivateAsync(licensing.CreateKey(Feature.Reports));

    Assert.True(result.IsValid);
    Assert.True(license.IsEnabled(Feature.Reports));
    Assert.False(license.IsEnabled(Feature.Analytics));
}
```

## Test an expiry

Replace the clock with a `TimeProvider` of your own, also after `AddLicensing`. Move it forward, then call [`Refresh`](xref:EntitleForge.Hosting.LicenseService.Refresh) instead of waiting for the hourly check:

```csharp
services.AddSingleton<TimeProvider>(clock);
```

## Test the whole web app

With `WebApplicationFactory`, replace the same services in `ConfigureTestServices`. It runs after your `Program.cs`, so the replacements win:

```csharp
builder.ConfigureTestServices(services =>
{
    services.AddSingleton(licensing.Product);
    services.AddSingleton(licensing.Product.CreateValidator());
    services.AddSingleton<ILicenseStore, MemoryLicenseStore>();
});
```
