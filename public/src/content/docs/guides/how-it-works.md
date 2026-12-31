---
title: How licensing works
description: What a license key contains, and what your app checks.
---

A license key is a small signed document. EntitleForge.Admin signs it with a private key, and your app checks the signature with the matching public key. Your app can tell a genuine key from a forged one, but can't create keys.

![EntitleForge sends the license key to the customer, who enters it in your app. Your app gets ProductLicense.cs, with the public key, from EntitleForge, and can check the license online.](../../../assets/how-licensing-works.svg)

## What a key contains

| Part | Meaning |
| --- | --- |
| Product | A key for another product is rejected |
| Edition | A label, such as Standard or Pro |
| Features | The features the key unlocks |
| Issue date and expiry | A key without an expiry never expires |
| Machine ID | Optional. The key then works on that machine only |
| Customer name | For showing "Licensed to" in your app |
| Offline only | Optional. The license is never checked online |

The contents are signed, not encrypted. Anyone with the key can read them, but any change makes the signature invalid.

Your app decides by **features**, not by edition. Two customers with the same edition can have different features.

The edition does set the [limits](limits.md), such as how many checks a customer may create. Their values are in your app, not in the key.

## What your app checks

When a key is entered, at startup, and then every hour, the app checks:

1. Is it a complete key, for this product?
2. Was it signed by a key this build trusts?
3. Is it for this machine?
4. Has it expired?
5. Has the clock been set back? This applies to licenses that expire or are checked online.
6. With [online checks](online-checks.md): did the server reject it, or has it been out of reach for too long?

The outcome is one [`LicenseStatus`](xref:EntitleForge.Validation.LicenseStatus). Only `Valid` unlocks features.

## Offline or online

By default, everything happens on the customer's machine. That makes keys dependable, and it means that **revoking a license doesn't affect a copy that is already installed**. If you need that, turn on [online license checks](online-checks.md) for the product.

## One license per installation

[`LicenseService`](xref:EntitleForge.Hosting.LicenseService) is a singleton, and holds one license for the whole app. All users of an installation share it.

## What it can't prevent

The checks run on a computer your customer controls. Someone who is willing to modify your compiled app can remove them, as with any licensing library. Signed keys stop forged and shared keys. They don't stop a determined person from patching your program.
