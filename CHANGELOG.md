# Changelog

Notable changes to EntitleForge. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

**Library** means the NuGet packages `EntitleForge` and `EntitleForge.AspNetCore`. **Server** means the app that issues licenses.
They share one version number.

## [Unreleased]

## [0.8.0] - Unreleased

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
