---
title: License statuses
description: Every license status, why it happens and what to do about it.
---

[`LicenseService.Current`](xref:EntitleForge.Hosting.LicenseService.Current) has a `Status`, and a `Message` in plain English that you can show to users. Only `Valid` unlocks features.

| Status | What happened | What to do |
| --- | --- | --- |
| `NotActivated` | No key was entered, or the license file can't be read | Enter the key. If one was entered before, look in the log for why the file can't be read |
| `Valid` | The license is in order | Nothing |
| `Malformed` | The text isn't a complete key | Copy the whole key again. Spaces, dashes and letter case don't matter |
| `WrongProduct` | The key is for another product | Use the key for this product |
| `UnknownSigningKey` | This build doesn't trust the signing key | Update the app. See [Replace a signing key](product-license-file.md#replace-a-signing-key) |
| `InvalidSignature` | The key was changed or forged | Get the original key from the vendor |
| `Expired` | The expiry date has passed | Renew, and enter the new key |
| `WrongMachine` | The key is for another machine | Get a key for this machine's ID |
| `ClockTampered` | The clock is earlier than a time the app has already seen | Correct the date and time. If the clock was ahead by mistake before and is right now, enter a newly issued key; with online checks, a successful check is enough |
| `Revoked` | The server says the license was revoked, or doesn't know it | Contact the vendor |
| `Replaced` | The license was moved to another machine | Enter the new key |
| `CheckOverdue` | The server was out of reach for longer than the grace period, or the clock was ahead during the last check | Restore the connection, then check again |

The last three only occur with [online checks](online-checks.md).

## React to a change

[`Changed`](xref:EntitleForge.Hosting.LicenseService.Changed) is raised when a license is activated, removed, expires or is rejected by the server. It can be raised on any thread, so a Blazor component must return to its own with `InvokeAsync`:

```csharp
protected override void OnInitialized() => License.Changed += OnLicenseChanged;

public void Dispose() => License.Changed -= OnLicenseChanged;

private void OnLicenseChanged() => _ = InvokeAsync(StateHasChanged);
```

> [!IMPORTANT]
> Always unsubscribe in `Dispose`. `LicenseService` lives as long as the app, so a component that stays subscribed is never freed.
