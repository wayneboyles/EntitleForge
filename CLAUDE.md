# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

EntitleForge is an application licensing library for ASP.NET Core and Blazor, plus an admin web app that issues the licenses.

## Commands

Run from the repository root. Needs the .NET 11 SDK.

```powershell
dotnet build EntitleForge.slnx                    # all projects in src/ and the test projects
dotnet test EntitleForge.slnx                     # all tests
dotnet run --project src/EntitleForge.Admin       # http://localhost:7080
dotnet run --project src/EntitleForge.Admin -- --reset-admin <user>   # create/reset an Administrator, then exit (prompts for a password)

./scripts/publish-admin.ps1                       # the app for win-x64, linux-x64 and linux-arm64, in artifacts/admin
./scripts/pack-linux.ps1                          # .deb and .rpm from it, in artifacts/linux (needs Docker)
./scripts/pack-docker.ps1                         # the Docker image from it, for the local Docker
./scripts/pack-msi.ps1                            # the Windows installer from it, in artifacts/windows (Windows only)
./scripts/test-msi-sandbox.ps1                    # tests the installer in Windows Sandbox, about 3 minutes; first: pack-msi.ps1 -Version 0.0.1

bash scripts/test-linux.sh debian:12 artifacts/linux-0.0.1 artifacts/linux   # install, update, remove in a container; first: pack-linux.ps1 -Version 0.0.1
bash scripts/test-docker.sh 0.6.0                 # the image from pack-docker.ps1, with compose.yaml

npm --prefix public ci                            # the website's packages; needs Node
npm --prefix public run dev                       # the website, on http://localhost:4321
npm --prefix public run build                     # into public/dist; also checks types and every link
./scripts/deploy-website.ps1 -Server <user@host>  # builds it and replaces the live website over SSH; only when asked to

dotnet tool restore                               # dotnet-ef and docfx, from dotnet-tools.json
dotnet ef migrations add <Name> --project src/EntitleForge.Admin --output-dir Data/Migrations
dotnet ef migrations has-pending-model-changes --project src/EntitleForge.Admin
```

- Tests (xUnit v3) are in `tests/`: `EntitleForge.Tests`, `EntitleForge.AspNetCore.Tests` and `EntitleForge.Admin.Tests`. Their shared settings and packages are in `tests/Directory.Build.props`, shared helpers in `tests/Shared`. EntitleForge.Admin is only partly covered (local requests, proxies and sign-in emails), and there is no lint configuration.
- Expected values in tests about shipped formats (`KeyFormatCompatibilityTests` and the "0.5.1" tests) must not be updated to make a test pass: a failure means shipped apps or issued keys would break.
- `EntitleForge Public.slnx` is an empty placeholder. The website is `public/`, see below; the `EntitleForge.Public` that some code mentions was its predecessor.
- Admin state (`licenses.db`, `dp-keys/`, `mail-outbox/`) goes to `Admin:DataPath`, which `appsettings.json` sets to `/Data` (`C:\Data` when run from the C: drive). Set `Admin__DataPath` to use a throwaway folder. `dotnet ef` runs `Program.cs` too, so it also creates that folder.
- Migrations are applied automatically at startup. With no users, create the first Administrator at `/Account/Setup`, with the code in `entitleforge-setup.txt` in the data folder (`SetupCode`). Each start makes a new code; never log it.
- Target framework, version and package metadata are shared in `src/common.props`. Projects other than the web apps generate XML docs, so undocumented public members give CS1591 warnings.

## Architecture

| Project | Role |
| --- | --- |
| `src/EntitleForge` | Core library, shared by customers' apps and Admin: key format, validation, machine ids, runtime license state |
| `src/EntitleForge.AspNetCore` | Gating for the consuming app: `RequireFeature` on endpoints, `FeatureGate`, `[RequiresFeature]`, `CascadingLicenseState` |
| `src/EntitleForge.Admin` | Blazor Server app (SQLite, Tabler UI): staff admin, REST API, customer portal |

### How a license flows

1. Admin defines a product (features = bits, editions = feature masks, limits = numbers with a value per edition) with its own ECDSA P-256 signing keys. Private keys are stored encrypted with Data Protection, so a database restored without its `dp-keys/` folder cannot sign licenses.
2. `ClientCodeGenerator` emits `ProductLicense.cs` for the product's app: a `Feature` flags enum, a `Limit` enum if the product has limits, and a `LicensedProduct` holding only public keys. The app passes it to `AddLicensing(...)`. Changes to `LicensedProduct`, `LicensedFeature`, `LicensedLimit` or `OnlineLicenseCheck` must be matched in this generator, which builds the source as strings.
3. `LicenseIssuer` signs a `LicenseData` through `LicenseKeyCodec`. With `CustomerRegistersMachine`, the key stays empty until a machine is registered in the portal.
4. In the app, `LicenseValidator` checks a key statelessly. `LicenseService` (singleton) adds the stateful rules: sealed on-disk store, clock rollback detection, online verdicts and grace period. `LicenseMonitor` re-checks on a timer.
5. If the product has online checks on, the app calls the anonymous `POST /api/v1/licenses/check`. The answer is signed with the product's key and carries the request's nonce. Any failure or unverifiable answer counts as "no answer", so the grace period applies. Without online checks, revoking a license does not disable an installed key.

### Website

`public/` is www.entitleforge.com: the overview page and all documentation, built with Astro and Starlight into plain files. `public/README.md` explains it.

- `scripts/generate.mjs` makes the API reference (XML comments in `src/`, through DocFX), the server guide (`deployment/README.md`) and the changelog. Edit those sources, never the generated pages.
- When library behaviour changes, update the guides in `public/src/content/docs/` too. Their `xref:` links name types and members, so renaming one breaks the build until the guide is updated.
- `docs/guides` and `docs/examples` only hold "moved" pages that READMEs of published NuGet packages link to. Don't remove them.
- Its Astro assets folder is `public/static`, because `public/public` would be confusing.

### Compatibility constraints

Shipped apps and issued keys depend on these:

- The `LicenseKeyCodec` binary layout is versioned by byte 0. Keys without flags must still be written as version 2, byte for byte. Add a version rather than changing one.
- Feature bits and keys, and edition codes, are permanent. Retire them; never reuse or renumber. Limit ids too.
- Limit values are only in the generated file, by edition code, never in the key. A product without limits must generate a file without any mention of them, so it compiles with older packages.
- `Product.Code` scopes the Machine ID and names the license folder, so changing it breaks machine-bound keys.
- Do not "fix" legacy-looking crypto strings: the Data Protection purpose `LicenseAdmin.SigningKeys.v1`, the application name `EntitleForge.Admin`, and the signing domain `applicensing/license-check/v1` in `LicenseCheckSigning`.

### Admin: three surfaces in one host

`Program.cs` gives each its own error handling, and each has its own authentication:

- **Staff UI** (`Components/Pages`): Identity cookie, interactive server rendering.
- **API** (`/api/v1`, `Api/`): API key scheme only, with scopes and optional per-product limits (`CanUseProduct`). Inaccessible items return 404, not 403.
- **Customer portal** (`/portal`, `Portal/` and `Components/Portal`): separate cookie, email sign-in codes and links. Always query licenses through `PortalSignInService.LicensesFor` so customers only reach their own.

`UsePublicEndpointGuards` (in `PortalSetup`) can limit dedicated ports to the API or portal, and enforces HTTPS for the portal. New static asset paths the portal needs must be allowed there. To check whether a request comes from this machine, use `LocalRequest.IsLocal`, never the remote address alone: behind an unconfigured proxy every visitor has a loopback address. Never build emailed links from the request's host.

### Admin conventions

- Account and portal pages are static SSR (`[ExcludeFromInteractiveRouting]` in their `_Imports.razor`) because setting cookies needs a real HTTP response. Use form posts there; `@onclick` will not work.
- `Components/Account/Profile` (the user's own profile) is static SSR too, but inside `MainLayout`. So the layout must work without a circuit: no `@onclick` for anything needed there. Tabler's JavaScript isn't loaded; `UserMenu` and the phone navigation in `MainLayout` use `<details>` instead.
- `AdminUserStore` encrypts authenticator keys and recovery codes. Its purpose `EntitleForge.UserTokens.v1` is permanent. It must never return null for a key it can't decrypt: Identity would then skip the second sign-in step.
- Staff actions that change data call `CurrentUser.RequireAsync(Policies.X)` right before the change, even if the page or button is already gated. It returns the user name for auditing. Check policies, never role names.
- Business services are singletons that create short-lived contexts from `IDbContextFactory<AdminDbContext>`. They report user-facing errors as `ArgumentException` (bad input) or `InvalidOperationException` (state conflict), which pages display and the API's issue endpoint maps to 400 and 409.
- `ulong` feature masks need the `maskConverter` in `AdminDbContext`, because SQLite has no unsigned 64-bit type.
- `<Icon Name="..."/>` throws for icons not listed in `Components/Shared/TablerIcons.cs`; add the SVG path there first.
- Admin must run as a Windows Service, under systemd and from a console. Resolve configured paths with `PathUtils.Resolve`, never against the current folder (a Windows Service starts in System32). `deployment/` has the installers and the server guide. The Windows service's name `EntitleForge` is permanent once released: the service account, and so the DPAPI-encrypted key ring, depends on it.
- Users see the product as "EntitleForge", never "EntitleForge Admin". Use `EntitleForge.Admin` only for the project itself.
- The Linux packages and the Docker image share `/opt/entitleforge`, `/etc/entitleforge`, `/var/lib/entitleforge` and the `entitleforge` command, all from `deployment/linux`. Removing a package never deletes the data folder.
- `scripts/test-msi.ps1` tests the Windows installer by installing it for real, so never run it on this computer: use `scripts/test-msi-sandbox.ps1`. That turns off Smart App Control inside the sandbox, which otherwise makes every install wait two minutes. Run it after any change to `deployment/windows/msi`: it proves that the signing keys survive an update. The MSI's `UpgradeCode` is permanent. The data folder is made by the app (`WindowsDataFolder`), not by the MSI, so removal can't delete it.
- The Windows installer can set up Caddy. The MSI only carries `caddy.exe`; `CaddySetup` (`--setup-caddy=…`) copies it, makes the service and writes `appsettings.Caddy.json`, because an MSI always removes what it installed. Never touch a Caddy without the registry mark `HKLM\SOFTWARE\EntitleForge\Caddy`. That key, its values and the MSI's `CADDY…` properties are permanent once released. The setup pages' code is in `deployment/windows/msi/actions` (.NET Framework) and shares `PublicName.cs` with the app. Caddy's version and checksum are at the top of `scripts/pack-msi.ps1`: check for security updates before a release.
- `.github/workflows/test.yml` builds, tests and checks for missing migrations on Linux and Windows, for pull requests to `main` and pushes to it.
- `.github/workflows/release.yml` releases the server app, and `publish-nuget.yml` the NuGet packages. Both are started by hand, from `main` only; the steps are at the top of each file. The release tests the Windows, Linux and Docker builds on clean machines and publishes those same files. `install.sh`, `compose.yaml` and the server guide download them by name, so don't rename them.
- `Admin:SettingsFile` names a settings file outside the app's folder (`ExternalSettings`). Installers set it; the app never guesses a location.
- Settings that Administrators change in the app are in the database, one `Settings` row per section, and only there: don't also read them from `appsettings.json`. Add a section as a flat class with `ISettingsSection`, mark secrets `[Sensitive]` so `SettingsStore` encrypts them, and add its page to `SettingsShell`. Section names, the names of sensitive properties and the purpose `EntitleForge.Settings.v1` are permanent. Settings needed before the database is open (paths, addresses, ports, proxies) stay in the file.
- The customer portal's settings are the section `Portal` (`PortalSettings`); only `Portal:Port` stays in the file, because it must match `Urls`. `PortalSettingsImport` copies the values of older versions once, at the first start. `UsePublicEndpointGuards` reads them for each portal request: use `PortalSetup.Current` there, and `SettingsStore` elsewhere.
- The customer portal's logo and color are the settings section `PortalBranding`. Logos are recognized by their first bytes; never allow SVG, because it can run scripts on the portal's origin.
- Staff dialogs use `Components/Shared/Dialog.razor` (a native `<dialog>`), not Tabler's modals, which need its JavaScript. Filter licenses by state with `WithStatus`, so lists, counts and dashboard links agree.
- While SMTP is off (the default), portal emails (including sign-in codes) are written to `mail-outbox/` instead of sent. A stored SMTP password must never be used with another host, port or encryption than it was saved for, nor sent to the page.
- Never open `licenses.db` directly while the app runs: on Linux, closing it drops SQLite's locks. Ask SQLite, as `ServerStatusService` does.

## Agent skills

### Issue tracker

Issues and specs are tracked in GitHub Issues on `wayneboyles/EntitleForge` (public), using the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

The five default labels: `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: `GLOSSARY.md` and `docs/adr/` at the repo root. See `docs/agents/domain.md`.
