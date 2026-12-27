# Security policy

## Report a vulnerability

**Don't open a public issue, discussion or pull request for a vulnerability.** Report it privately on GitHub:

1. Open the [private report form](https://github.com/wayneboyles/EntitleForge/security/advisories/new). You need a GitHub account.
2. Describe the problem and submit it. Only you and the maintainers can see the report.

If you can't use the form, open a public issue that only asks for a private way to contact the maintainer. Don't include any details of the problem.

### What to include

- The part affected: a library, the Admin app, the REST API, the customer portal or the Windows installer.
- The version or commit, and the operating system.
- The steps to reproduce it, or a small proof of concept.
- What an attacker gains, and what access they need first.
- Any setup that matters, such as a reverse proxy.

Use made-up data. **Never send private signing keys, `dp-keys` files, databases, API keys or real customer details**, even in a private report.

### What happens next

1. The maintainer replies in the report, and may ask for more details.
2. If the problem is confirmed, a fix is prepared in private.
3. The fix and a security advisory are published. You are credited, unless you prefer not to be.

EntitleForge is maintained by one person, so please allow time for a fix before you share details with others.

## Supported versions

EntitleForge has not reached version 1.0. Security fixes are made to the latest version on the `main` branch only.

## What counts as a vulnerability

Examples of what to report:

- Creating or changing a license key that an app accepts, without the private signing key.
- Getting a private signing key out of the Admin app, other than through the password-protected backup.
- Faking or replaying the answer to an online license check.
- Reaching a locked page, endpoint or `FeatureGate` in an unmodified app without the licensed feature.
- Signing in without permission, or doing more than a role or an API key's scopes and products allow.
- Seeing or changing another customer's licenses in the customer portal.
- Creating the first Administrator without the setup code.

These are known limits, not vulnerabilities:

- Removing the checks by modifying an app on a computer you control.
- An administrator of a machine reading that machine's license file. The key in it is signed, so changing it makes it invalid.
- Reading the contents of a license key. Keys are signed, not encrypted.
- A revoked license that keeps working where online checks are off, or where the license is *Offline only*.

If you aren't sure, report it privately.

Only test against your own installation, never someone else's.

## If you run the Admin app

- Put it behind HTTPS, and set `Api:KnownProxies` when you use a reverse proxy. See the [server guide](deployment/README.md#make-it-reachable-from-other-machines).
- Protect the data folder. On Linux, the key ring in `dp-keys` is not encrypted, so file permissions are its only protection.
- Keep a password-protected backup of every signing key offline.
- If a private signing key leaks, treat every license signed with it as forgeable, and [replace the key](public/src/content/docs/guides/product-license-file.md#replace-a-signing-key).
