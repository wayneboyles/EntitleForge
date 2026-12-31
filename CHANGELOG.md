# Changelog

Notable changes to EntitleForge. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

**Library** means the NuGet packages `EntitleForge` and `EntitleForge.AspNetCore`. **Server** means the app that issues licenses.
They share one version number.

## [Unreleased]

## [0.9.0] - 2026-12-31

### Added

- **Library:** limits, numbers that depend on the license's edition, such as 10 checks for Standard and 50 for Pro. `license.GetLimit(Limit.MaxChecks)` returns
  the value for the active license, and 0 without a valid one.
- **Server:** a product has a *Limits* tab, and each edition can have its own values. They go into `ProductLicense.cs`, so license keys don't change and keys
  already issued work with limits too. A `ProductLicense.cs` with limits needs version 0.9.0 of the packages.

## [0.8.7] - 2026-12-31

### Added

- **Server:** the Windows installer can install Caddy and set it up as the HTTPS proxy, with a certificate from Let's Encrypt or your own. Only the customer
  portal and the API become public, unless you also choose the staff pages. Removing EntitleForge asks whether to remove Caddy too.

### Changed

- **Server:** the Windows installer shows the EntitleForge logo instead of the standard setup pictures.

### Security

- The server guide's steps for Caddy on Windows now turn off Caddy's admin API and run it with an account of its own. Before, any program on the server could change
  what Caddy does. If you followed the steps of 0.8.6, add `admin off` and change the service's account.

## [0.8.6] - Released with 0.8.7

### Added

- **Server:** all settings of the customer portal are on the settings page, under *Customer portal*. Changes apply without a restart. This
  includes limits that were not documented before, such as how long customers stay signed in.
- The server guide has the steps for HTTPS on Windows, with Caddy as a service, and for using your own certificate.

### Changed

- **Server:** the settings under `Portal` moved from the settings file and environment variables to the database. The first start copies them;
  after that they are ignored there, and the log says so if they differ. `Portal:Port` stays in the file, next to `Urls`.
- **Server:** the portal's logo and color are now under *Settings*, *Portal branding*.

### Fixed

- **Server:** with the customer portal turned off, the port set with `Portal:Port` served the staff pages. It now serves nothing.

## [0.8.5] - 2026-12-29

### Added

- **Server:** the customer portal can show your logo and color. Set them under *Settings*, *Customer portal*. The button in sign-in emails uses the color too.
- **Server:** the license list can be filtered by licenses that expire within 30 days and those waiting for a machine. The numbers on the
  dashboard open the matching list.
- **Server:** the dashboard lists licenses that need attention, and shows the first steps on a new server.
- **Server:** a customer can be added while issuing a license, and customers can be searched there.
- **Server:** the license and customer lists have pages and can be sorted. Filters are part of the address, so they survive *Back* and can be
  bookmarked.

### Changed

- **Server:** revoking a license asks for confirmation, and says what happens to installed apps.
- **Server:** customers and users are added and edited in dialogs, and a customer's page starts with their licenses.
- **Server:** *Issue license* is no longer in the menu. The button is on the dashboard, the license list and each customer.
- **Server:** license lists fit on phones, and show when a license expires soon.
- **Server:** the customer portal shows usable licenses first and folds expired and cancelled ones away. It warns before a license expires, and
  explains what to do when a license needs a Machine ID.
- **Server:** the sign-in page of the customer portal has separate buttons to send a new code and to use another email address.

### Fixed

- **Server:** when the browser refused to copy a license key, the customer portal still said *Copied* and the staff page said nothing. Both now
  explain how to copy it by hand.
- **Server:** the *Documentation* link in the footer had no address.

## [0.8.0] - Released with 0.8.5

### Added

- **Server:** a profile page, where users change their display name, email address and password.
- **Server:** two-factor authentication with an authenticator app, and recovery codes. Each user turns it on under *Profile*. An Administrator can
  turn it off for someone who lost their phone, and `reset-admin` turns it off too.

### Fixed

- **Server:** the menu under the user name didn't open, and neither did the navigation on phones.

## [0.7.1] - 2026-12-28

The first version of the server with installers: those listed under 0.6.0 were not released, and there is no 0.7.0.

### Added

- **Server:** a settings page for Administrators. Email is set up there, with a button that sends a test email. Changes apply without a restart.
- **Server:** a status page with the locations and sizes of the data, the free disk space, the version and the account the app runs as.

### Changed

- **Server:** email settings are kept in the database, with the SMTP user name and password encrypted. `Email:From`, `Email:FromName` and
  `Email:Smtp` in a settings file or environment variable are ignored: enter them under *Settings*, *Email*. `Email:PickupDirectory` stays in the file.
- **Server:** signing in to an SMTP server without encryption is refused.

## [0.6.0] - 2026-12-26

### Added

- **Server:** Windows installer (`.msi`) with setup screens, Start menu shortcuts and an `entitleforge` command.
- **Server:** `.deb` and `.rpm` packages for Linux, on x64 and ARM64, and an install script that also updates.
- **Server:** Docker image and `compose.yaml`.
- **Server:** `Admin:SettingsFile` keeps the settings in a file outside the app's folder.
- **Server:** `Api:KnownProxies` accepts address ranges, such as `172.18.0.0/16`.
- **Server:** the footer shows the installed version.
- **Server:** Administrators see a notice when a newer version is released. `Updates:Check` turns the daily check off.
- Guide to HTTPS with Caddy, nginx and Docker, and to keeping the staff pages private.

### Changed

- **Library:** `FeatureMask.Of(null)` throws an exception.
- **Server:** the Windows service, its account and its folders are named `EntitleForge` instead of `EntitleForgeAdmin`.

### Removed

- **Server:** the PowerShell install script. The Windows installer replaces it.

### Fixed

- **Library:** a mistake with the computer's clock is cleared by a newer key or a successful online check.
- **Server:** editions that contain retired features can be issued again, without those features.

### Security

- **Library:** setting the clock back no longer revives an expired license.
- **Library:** a revocation is kept and retried when it can't be saved.
- **Library:** `FeatureGate` stays locked when no feature is given.
- **Server:** signing out of the customer portal ends the session.
- **Server:** a first install on Windows refuses a data folder that another user made.

[Unreleased]: https://github.com/wayneboyles/EntitleForge/compare/b13fd05...main
[0.6.0]: https://github.com/wayneboyles/EntitleForge/compare/e50a3b7...b13fd05
