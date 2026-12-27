# EntitleForge

License keys for .NET apps. Keys are signed with ECDSA P-256 and checked on the machine itself, so your app keeps working without an internet connection. Your app only holds public keys, so it can check license keys but never create them.

For ASP.NET Core and Blazor apps, install [`EntitleForge.AspNetCore`](https://www.nuget.org/packages/EntitleForge.AspNetCore) instead. It includes this package.

## Before you start

You need the self-hosted [EntitleForge app](https://github.com/wayneboyles/EntitleForge#quick-start) to define your product and issue keys. Create a product there, then download `ProductLicense.cs` from its **App integration** tab and add it to your app.

## Use it

```csharp
using AcmeOps.Licensing; // the namespace in your ProductLicense.cs
using EntitleForge.Hosting;

builder.Services.AddLicensing(ProductLicense.Product, builder.Configuration);
```

Then use `LicenseService` from dependency injection:

```csharp
var result = await license.ActivateAsync(key);

if (license.IsEnabled(Feature.Reports))
{
    // The license is valid and includes this feature.
}
```

## More

- [Worker service example](https://github.com/wayneboyles/EntitleForge/blob/main/public/src/content/docs/examples/worker-service.md)
- [All documentation](https://github.com/wayneboyles/EntitleForge#documentation)
- [Report a security problem privately](https://github.com/wayneboyles/EntitleForge/blob/main/SECURITY.md)
