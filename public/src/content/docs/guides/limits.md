---
title: Limits
description: Give each edition its own numbers, such as how many checks a customer may create, and enforce them in your app.
---

A feature is on or off. A limit is a number, such as `MaxChecks`, and each edition can have its own value:

| Edition | MaxChecks |
| --- | --- |
| Standard | 10 (the default) |
| Pro | 50 |
| Enterprise | 200 |

Limits need version 0.9.0 or later of the `EntitleForge` packages and the EntitleForge server.

## Define a limit

1. In EntitleForge, open the product's **Limits** tab. Add a limit with the key `MaxChecks` and the default `10`.
2. On the **Editions** tab, edit Pro and enter `50`, then edit Enterprise and enter `200`. Leave Standard empty, so it gets the default.
3. Download [ProductLicense.cs](product-license-file.md) again and ship a build with it.

A value is a whole number of 0 or more, or `unlimited`.

## Enforce it

[`GetLimit`](xref:EntitleForge.Hosting.LicenseService.GetLimit*) returns the value for the active license. EntitleForge doesn't know how many checks there are, so your app counts them and compares:

```csharp
/// <summary>
/// Creates checks, up to the number the license allows.
/// </summary>
/// <param name="license">The app's license state.</param>
/// <param name="db">The app's database.</param>
public sealed class CheckService(LicenseService license, AppDbContext db)
{
    /// <summary>
    /// Adds a check.
    /// </summary>
    /// <param name="check">The check to add.</param>
    /// <returns>A task that completes when the check is saved.</returns>
    /// <exception cref="InvalidOperationException">The license doesn't allow another check.</exception>
    public async Task AddAsync(Check check)
    {
        var limit = license.GetLimit(Limit.MaxChecks);
        if (await db.Checks.CountAsync() >= limit)
        {
            throw new InvalidOperationException($"Your license allows {limit} checks.");
        }

        db.Checks.Add(check);
        await db.SaveChangesAsync();
    }
}
```

Do this on the server, where the work happens, as you would for a [feature](gate-features.md).

| License | `GetLimit` returns |
| --- | --- |
| Valid, and the edition has its own value | That value |
| Valid, and the edition has none, or was added after this build | The default |
| None, expired or revoked | 0 |
| Valid, and the value is `unlimited` | [`LicensedLimit.Unlimited`](xref:EntitleForge.Products.LicensedLimit.Unlimited), the largest `long` |

Because unlimited is the largest number, the comparison above needs no special case. Check for it only when you show the limit to users.

Decide what happens to customers who already have more than their limit, for example after their license expires. The code above keeps their checks, and only refuses new ones.

## Change a value

The values are in your app, not in the license key. The key only says which edition it is for, and is signed, so customers can't change it. This means:

- Keys you issued before you added the limit work with it. You don't need to replace them.
- A new value takes effect when customers install a build with the new `ProductLicense.cs`. It then applies to everyone with that edition.
- A single customer can't have their own value. Create an edition for them instead.

## Retire a limit

A limit can't be deleted, but you can retire it. It then disappears from the editions, and stays in `ProductLicense.cs` with its values, marked `[Obsolete]`. Your app keeps working, and the compiler shows you where the limit is still used.
