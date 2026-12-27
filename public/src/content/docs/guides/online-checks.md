---
title: Online license checks
description: Make a revoked license stop working in installed apps.
---

With online checks, your app regularly asks EntitleForge.Admin whether its license is still good. A revoked license then stops working in installed apps.

Without them, revoking a license has no effect on a copy that is already installed.

## Turn them on

1. In EntitleForge.Admin, set `Api:PublicUrl` to an HTTPS address that installed apps can reach.
2. Turn on the online license check in the product's **Overview** tab. Choose the interval and the number of days the app may run without contact.
3. Download [ProductLicense.cs](product-license-file.md) again, and ship a build with it.

There is no code to write. The file now contains:

```csharp
OnlineCheck = new()
{
    ServerUrl = new("https://licensing.example.com/"),
    Interval = TimeSpan.FromHours(24),
    GracePeriod = TimeSpan.FromDays(14),
},
```

The interval must be at least a minute, and the grace period at least as long as the interval.

## What happens

| Event | Result |
| --- | --- |
| A key is entered | It is confirmed first. A revoked or replaced key is refused |
| A key is entered, but the server can't be reached | The key is accepted, and the grace period starts |
| The interval has passed | The license is confirmed in the background |
| The server says the license is revoked or unknown | It stops working at once, with status `Revoked` |
| The license was moved to another machine | It stops working at once, with status `Replaced` |
| The server can't be reached | The app keeps working for the grace period, and tries again at the next [re-check](configuration.md) |
| The grace period runs out | The status becomes `CheckOverdue` until a check succeeds |
| The clock was ahead during the last check and is then set back | The status becomes `CheckOverdue` until a check succeeds |

A rejection is saved on the machine. Restarting the app, blocking the network, or removing and re-entering the key doesn't undo it. If you restore the license on the server, the next successful check unlocks the app again.

## Customers without internet access

When you issue the license, turn on **Offline only**. The app then never checks it online. Revoking that license has no effect where it is installed, so give it an expiry date if you may need to end it.

## Show it to the user

[`LicenseService`](xref:EntitleForge.Hosting.LicenseService) has what a license page needs:

| Member | Meaning |
| --- | --- |
| `ChecksOnline` | The active license is checked online |
| `LastConfirmedUtc` | When the server last confirmed it, or when the grace period started |
| `ConfirmBeforeUtc` | When it stops working if the server stays out of reach |
| `LastCheckError` | Why the last check failed |
| `CheckOnlineAsync()` | Checks now, for a "Check now" button |

## What is sent

The app sends the product ID, the license ID, the machine ID and a random number. The machine ID is a hash. The customer's name and the key itself are not sent. The server also sees the caller's IP address, and records it with the last check.

The answer is signed with your product's signing key and repeats the random number. A fake server can't say "valid", and an old answer can't be replayed.

> [!WARNING]
> Use HTTPS. Over plain HTTP the answers still can't be faked, but others on the network can read the license and machine IDs. The app logs a warning.

## Use your own connection

To route checks through a gateway of your own, implement [`ILicenseCheckClient`](xref:EntitleForge.Hosting.Checks.ILicenseCheckClient) and register it after `AddLicensing`:

```csharp
builder.Services.AddLicensing(ProductLicense.Product, builder.Configuration);
builder.Services.AddSingleton<ILicenseCheckClient, GatewayLicenseCheckClient>();
```

The answer is verified after your client returns it, so your client doesn't need to be trusted.
