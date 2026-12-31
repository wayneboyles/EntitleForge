# Running EntitleForge on a server

EntitleForge runs as a Windows Service, as a systemd service on Linux, or in Docker. It is the same app everywhere.

| | Windows | Linux | Docker |
| --- | --- | --- | --- |
| Runs as | Service `EntitleForge` | systemd service `entitleforge` | Container `entitleforge` |
| Settings | `C:\Program Files\EntitleForge\appsettings.Production.json` | `/etc/entitleforge/appsettings.json` | `environment` in `compose.yaml` |
| Data folder | `C:\ProgramData\EntitleForge` | `/var/lib/entitleforge` | Volume `entitleforge` |
| Key ring (`dp-keys`) | Encrypted with DPAPI for the service's account | Not encrypted, so file permissions are its only protection | Not encrypted: anyone who can use Docker can read it |
| Log | Event Viewer, Application log, source `EntitleForge` | `sudo journalctl -u entitleforge` | `docker compose logs` |

## Install on Linux

For servers with systemd, on x64 or ARM64: Debian 12, Ubuntu 22.04, RHEL 9 or Fedora, and later versions. .NET is included.

```bash
curl -fsSL https://github.com/wayneboyles/EntitleForge/releases/latest/download/install.sh | sudo sh
```

It downloads the `.deb` or `.rpm` package, checks it, installs it and starts the service. You can also download the package from
the [releases page](https://github.com/wayneboyles/EntitleForge/releases) and install it with `sudo apt install ./<file>` or
`sudo dnf install ./<file>`.

Then create the first Administrator:

1. Show the setup code with `sudo entitleforge setup-code`.
2. Open <http://localhost:7080/Account/Setup> in a browser on the server. From another computer, use an SSH tunnel:
   `ssh -L 7080:localhost:7080 <server>`, then open the same address on your computer.
3. After adding a product, save a backup of its signing key on the product's keys tab.

To **update**, run the install command again. Settings and data are kept.

To change **settings**, edit `/etc/entitleforge/appsettings.json` with `sudo`, then run `sudo systemctl restart entitleforge`.
Don't edit the files in `/opt/entitleforge`: updates replace them. [Email](#set-up-email) and [the customer portal](#set-up-the-customer-portal) are set up in the app.

To **remove** it, run `sudo apt remove entitleforge` or `sudo dnf remove entitleforge`. The data folder is always kept.

## Install with Docker

1. In an empty folder, download [`compose.yaml`](docker/compose.yaml):

   ```bash
   curl -fsSLO https://github.com/wayneboyles/EntitleForge/releases/latest/download/compose.yaml
   ```

2. Start it with `docker compose up -d`.
3. Show the setup code with `docker compose exec entitleforge entitleforge setup-code`.
4. Open <http://localhost:7080/Account/Setup> and create the first Administrator.

To **update**, run `docker compose pull`, then `docker compose up -d`.

To change **settings**, add them to `environment` in `compose.yaml`, with two underscores between the parts: `Api:PublicUrl`
becomes `Api__PublicUrl`. Then run `docker compose up -d`. [Email](#set-up-email) and [the customer portal](#set-up-the-customer-portal) are set up in the app.

The customer portal and the API answer only over HTTPS, even on the Docker computer itself: to the app, requests from outside the
container never look local. [Set up a proxy](#make-it-reachable-from-other-machines) to use them.

> `docker compose down --volumes` deletes the licenses and signing keys. Without `--volumes` they are kept.

## Install on Windows

For Windows 10, Windows 11 and Windows Server 2016 or later, on x64. .NET is included.

1. Download `entitleforge-windows-x64.msi` from the [releases page](https://github.com/wayneboyles/EntitleForge/releases) and
   open it. The installer isn't signed yet, so Windows warns about an unknown publisher. Compare its checksum with the one on the
   releases page first: `Get-FileHash .\entitleforge-windows-x64.msi`.
2. The page *Install Caddy* is optional. It makes the server [reachable over HTTPS](#let-the-installer-set-up-https). Without it, EntitleForge only answers on the
   server itself.
3. On the last page, leave *Open EntitleForge in the browser* ticked. The first page asks for a setup code: open the Start menu,
   *EntitleForge*, *Show setup code*.
4. Create the first Administrator. To do this from another computer, first
   [make the app reachable](#make-it-reachable-from-other-machines), and use HTTPS: the code and the new password are sent through it.
5. After adding a product, save a backup of its signing key on the product's keys tab. See [Back up](#back-up) for why.

To install without any questions, run this in a prompt opened with *Run as administrator*:

```powershell
msiexec /i entitleforge-windows-x64.msi /qn /l*v install.log
```

To **update**, open the newer `.msi`. Settings and data are kept. If an update fails, Windows puts the old version back.

To **remove** it, use *Installed apps* in Windows Settings. The data folder and `appsettings.Production.json` are always kept. Don't
delete the data folder without a backup of the signing keys.

### Let the installer set up HTTPS

Tick *Install Caddy* during setup, and [Caddy](https://caddyserver.com) runs as a service in front of EntitleForge when setup ends. First:

- Make a public name, such as `licensing.example.com`, point to the server.
- Free ports 80 and 443. IIS often uses them.
- Let both ports through your router. Setup opens them in Windows Firewall.

On the page, you choose:

- **Staff pages.** Normally only the customer portal and the API are public, and staff open <http://localhost:7080> on the server. Tick the box to
  let them sign in from anywhere.
- **Certificate.** Caddy can get a free one from Let's Encrypt and renew it. By using it, you agree to
  [its terms](https://letsencrypt.org/repository/). Or choose your own: a PEM file with the certificate, followed by any intermediate certificates, and one
  with its key, without a password.

Setup also tells EntitleForge about Caddy and enters the public address, so [the steps for other proxies](#make-it-reachable-from-other-machines) aren't needed. An
address that you already set is kept.

| What | Where |
| --- | --- |
| The EntitleForge site | `C:\Program Files\Caddy\sites\entitleforge.caddy` |
| Your own sites | `C:\Program Files\Caddy\Caddyfile`, or more files in `sites` |
| Certificates | `C:\ProgramData\Caddy` |
| What EntitleForge needs to know | `C:\Program Files\EntitleForge\appsettings.Caddy.json`, which overrides `appsettings.Production.json` |

After a change, run `Restart-Service caddy`, and for the last file `Restart-Service EntitleForge`. To **change the name**, edit it in the site and in the settings file, and
under *Settings*, *Customer portal*. To **renew your own certificate**, replace `entitleforge.crt` and `entitleforge.key` in `C:\ProgramData\Caddy\certificates`, then
restart Caddy.

**Updates** of EntitleForge also update this Caddy, unless you installed a later one yourself. They keep its sites.

**Removing** EntitleForge asks whether to remove Caddy too. Choose *No* if it also serves other sites: only the EntitleForge site goes. If you choose
*Yes*, sites that you added are kept as files, but nothing serves them.

A Caddy that was already on the server is never changed. [Add EntitleForge to it yourself](#make-it-reachable-from-other-machines).

Without questions, for example:

```powershell
msiexec /i entitleforge-windows-x64.msi /qn INSTALLCADDY=1 CADDYNAME=licensing.example.com
```

`CADDYSTAFF=1` makes the staff pages public. `CADDYOWNCERTIFICATE=1` uses the files in `CADDYCERTIFICATE` and `CADDYKEY`. When removing with `/qn`, Caddy stays unless you
add `REMOVECADDY=1`.

### If the install stops

Open Event Viewer, *Windows Logs*, *Application*, and look for the sources `EntitleForge` and `MsiInstaller`.

If a folder belongs to someone else, look at what is in it and who made it. Any user can create folders in `C:\ProgramData`, and
would keep access to the licenses and signing keys. Move the folder away and install again. Only if you made it yourself, take it
over for Administrators instead: `icacls <folder> /setowner *S-1-5-32-544 /T`.

## Settings on Windows

Edit `C:\Program Files\EntitleForge\appsettings.Production.json` as an administrator, then run
`Restart-Service EntitleForge`. Don't edit `appsettings.json`: updates replace it.

Only administrators and the service can read the file. [Email](#set-up-email) and [the customer portal](#set-up-the-customer-portal) are set up in the app.

## Set up email

Customers sign in to the portal with a code sent by email. Until SMTP is on, those emails are only written to the `mail-outbox` folder
in the data folder.

1. Sign in as an Administrator and open *Settings*, *Email*.
2. Enter the sender and your SMTP server, and turn on *Send email through SMTP*.
3. Select *Send test email*. If it fails, the page shows the server's answer.
4. Save. The settings apply to the next email, without a restart.

The settings are kept in the database, with the user name and password encrypted. `Email:From`, `Email:FromName` and `Email:Smtp` in a
settings file or environment variable are ignored.

*Settings*, *Status* shows where the data folder, the database and the settings file are on this server.

## Set up the customer portal

Sign in as an Administrator and open *Settings*, *Customer portal*. There you turn the portal on or off, and set its title, public address
and support address, the limits for signing in, and how often customers can move a license to another machine. Changes apply without a restart.

The settings are kept in the database. Version 0.8.6 copies them there from the settings file and environment variables the first time it
starts. After that, everything under `Portal` in a settings file or environment variable is ignored, except `Portal:Port`, which reserves
[a port for the portal](#keep-the-staff-pages-private).

## Show your brand in the customer portal

Customers see a neutral portal until you add your own logo and color.

1. Sign in as an Administrator and open *Settings*, *Portal branding*.
2. Choose a logo: PNG, JPEG or WebP, up to 100 KB. It is shown on white.
3. Pick a color for buttons and links. The preview shows the result.
4. Save. Customers see it on the next page they open. The button in sign-in emails uses the color too.


## Keep the settings in another folder

The Linux packages and the Docker image already do this. Elsewhere, set `Admin:SettingsFile` to the full path of a JSON file, for example with the environment variable `Admin__SettingsFile`.
The app reads it after its own `appsettings.json`, so it only needs the settings you change. Environment variables and the
command line still override it. If the file is missing, the app doesn't start.

`--reset-admin` needs the same setting, or it opens the database in another folder.

## Make it reachable from other machines

The app only listens on `localhost`. For everyone else, put a reverse proxy with HTTPS in front of it. The examples use
[Caddy](https://caddyserver.com/docs/install) or nginx on the same server, and the name `licensing.example.com`.

A free certificate from Let's Encrypt needs a public name that points to the server, and ports 80 and 443 open to the internet. Never
open port 7080.

### 1. Tell EntitleForge about the proxy

Add this to the [settings file](#running-entitleforge-on-a-server), then restart EntitleForge:

```json
"Api": {
  "KnownProxies": [ "127.0.0.1", "::1" ],
  "PublicUrl": "https://licensing.example.com"
}
```

> **Don't skip `Api:KnownProxies`.** Through a proxy on the same machine, every visitor appears to come from this machine. If the
> proxy sends the headers below but isn't listed here, the portal and the API refuse its visitors. If it doesn't send them, the app
> can't tell those visitors from local ones, and HTTPS isn't enforced.

- `Api:KnownProxies` also takes a range, such as `172.18.0.0/16`, for a proxy whose address changes. Everything in the range is
  trusted to say who the visitor is, so never use a range that visitors can connect from.
- `Api:PublicUrl` is where installed apps do their online license checks. It goes into the `ProductLicense.cs` that you generate.

Then open *Settings*, *Customer portal* and enter the same address as *Public address*. Sign-in emails link to it; without it they contain
only the code.

### 2. Set up the proxy

**Caddy** gets the certificate, renews it and sends the headers by itself. This is the whole `Caddyfile`, which is
`/etc/caddy/Caddyfile` on Linux:

```caddyfile
licensing.example.com {
	reverse_proxy 127.0.0.1:7080
}
```

Then run `sudo systemctl reload caddy`. On Windows, follow [Caddy on Windows](#caddy-on-windows) instead.

**nginx** needs the headers and WebSockets spelled out. Save this as `/etc/nginx/conf.d/entitleforge.conf`:

```nginx
map $http_upgrade $connection_upgrade {
    default upgrade;
    ''      close;
}

server {
    listen 80;
    listen [::]:80;
    server_name licensing.example.com;

    location / {
        proxy_pass http://127.0.0.1:7080;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-For $remote_addr;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection $connection_upgrade;
    }
}
```

Then check it, load it, and let [Certbot](https://certbot.eff.org/) add HTTPS to it:

```bash
sudo nginx -t && sudo systemctl reload nginx
sudo certbot --nginx --redirect -d licensing.example.com
```

On RHEL and Fedora, SELinux blocks nginx from connecting to the app until you run `sudo setsebool -P httpd_can_network_connect 1`.

**Another proxy** must keep the `Host` header, send `X-Forwarded-For` and `X-Forwarded-Proto`, and allow WebSockets.

#### Caddy on Windows

The [Windows installer](#install-on-windows) can do all of this for you, including step 1. On a server where you skipped its *Install Caddy* page, remove
EntitleForge and install it again: settings and data are kept.

To set it up by hand instead, for example because the server already has Caddy, use PowerShell opened with *Run as administrator*. Ports 80
and 443 must be free: IIS often uses them.

1. Create a folder that only administrators can change:

   ```powershell
   New-Item -ItemType Directory "C:\Program Files\Caddy"
   ```

2. Download Caddy for Windows amd64 from [caddyserver.com](https://caddyserver.com/download) and save it there as `caddy.exe`.
3. Create the `Caddyfile`, with your own name in it. `admin off` matters: without it, any program on the server can change what Caddy does.

   ```powershell
   @'
   {
       admin off
   }

   licensing.example.com {
       reverse_proxy 127.0.0.1:7080
   }
   '@ | Set-Content "C:\Program Files\Caddy\Caddyfile"
   ```

4. Open the ports in the Windows firewall:

   ```powershell
   New-NetFirewallRule -DisplayName "Caddy" -Direction Inbound -Protocol TCP -LocalPort 80,443 -Action Allow
   ```

5. Run Caddy as a service, with an account of its own that can't change the server:

   ```powershell
   New-Service -Name caddy -DisplayName "Caddy" -StartupType Automatic -BinaryPathName '"C:\Program Files\Caddy\caddy.exe" run --config "C:\Program Files\Caddy\Caddyfile"'
   sc.exe config caddy obj= "NT SERVICE\caddy"
   Start-Service caddy
   ```

After a change to the `Caddyfile`, run `Restart-Service caddy`. If the site doesn't open, run `Stop-Service caddy` and start Caddy in the
window to see the error:

```powershell
& "C:\Program Files\Caddy\caddy.exe" run --config "C:\Program Files\Caddy\Caddyfile"
```

#### Use your own certificate

For a server that isn't on the internet, or a certificate you bought, name its files in the `Caddyfile`. They must be PEM files, so
convert a `.pfx` file first. You renew this certificate yourself.

```caddyfile
licensing.example.com {
	tls C:/certs/cert.pem C:/certs/key.pem
	reverse_proxy 127.0.0.1:7080
}
```

### 3. Check it

From another computer, open `https://licensing.example.com/portal`. You should see the customer portal's sign-in page.

| You see | Cause |
| --- | --- |
| *The customer portal is only available over HTTPS* | `Api:KnownProxies` doesn't list the proxy, or the proxy doesn't send `X-Forwarded-Proto` |
| Staff pages open, but buttons do nothing | The proxy doesn't pass on WebSockets |
| Error 502 | EntitleForge isn't running, or SELinux blocks nginx |

### With Docker

Let Caddy run next to EntitleForge. In `compose.yaml`, uncomment the setting that starts with `Api__KnownProxies__0`, and enter
the public address under *Settings*, *Customer portal*. If installed apps do online license checks, also uncomment `Api__PublicUrl`. Then add this under
`services`:

```yaml
  caddy:
    image: caddy:2
    restart: unless-stopped
    command: caddy reverse-proxy --from licensing.example.com --to entitleforge:7080
    ports:
      - "80:80"
      - "443:443"
    volumes:
      - caddy:/data
```

Add `caddy:` under `volumes` at the end of the file as well, then run `docker compose up -d`. With a proxy outside Docker, on the same
computer, uncomment the same settings and use the examples above. Either way, keep `127.0.0.1` in the `ports` of `entitleforge`.

### Keep the staff pages private

The examples also make the staff sign-in page public. To publish only the portal and the API, give each a port of its own. The
portal's port serves nothing but the portal, and the API's port nothing but the API:

```json
"Urls": "http://localhost:7080;http://localhost:7081;http://localhost:7082",
"Api": { "Port": 7082 },
"Portal": { "Port": 7081 }
```

Add these to the settings from step 1, restart EntitleForge, and point the proxy at the new ports. With Caddy:

```caddyfile
licensing.example.com {
	redir / /portal
	reverse_proxy /api/* 127.0.0.1:7082
	reverse_proxy 127.0.0.1:7081
}
```

With nginx, use one `location` for `/api/` and one for `/`, each with the same `proxy_set_header` lines. Staff then open
<http://localhost:7080> on the server, or through an SSH tunnel.

## Hear about new versions

When a newer version is released, Administrators see a notice with a link to it. Closing the notice hides it in that browser until
the version after that. EntitleForge never downloads or installs an update by itself.

To find out, the server asks GitHub once a day which version is the latest. GitHub sees the server's IP address, but nothing about
the installation. To turn it off, set `Updates:Check` to `false`: in the settings file, `"Updates": { "Check": false }`, or in
`compose.yaml`, `Updates__Check: "false"`. Then restart EntitleForge.

## Reset an Administrator

On Linux, run `sudo entitleforge reset-admin <user>`. With Docker, run
`docker compose exec entitleforge entitleforge reset-admin <user>`.

On Windows, in a prompt opened with *Run as administrator*, run `entitleforge reset-admin <user>`.

This sets a new password, unlocks the account and turns off its two-factor authentication.

## Two-factor authentication

Users turn it on for themselves: click your name, then *Profile*, *Two-factor authentication*. Signing in then takes the password and a
code from an authenticator app. Each user gets ten recovery codes, for when the phone is lost.

Someone without phone and codes needs an Administrator: *Users*, *Manage*, *Turn off two-factor*. If you are the only Administrator,
[reset your account](#reset-an-administrator).

The codes depend on the time, so the server's clock must be right.

## Back up

Stop the service, copy the whole data folder, and start it again. The copy holds the signing keys, so keep it as safe as them.

On Linux:

```bash
sudo systemctl stop entitleforge
sudo sh -c 'umask 077; tar -czf /root/entitleforge-backup.tar.gz -C /var/lib entitleforge'
sudo systemctl start entitleforge
```

With Docker:

```bash
docker compose stop
docker run --rm -v entitleforge:/data:ro busybox tar -cz -C /data . > entitleforge-backup.tar.gz
docker compose start
```

> **On Windows, that copy alone can't be restored to another server.** The key ring only opens for this service on this
> installation of Windows. Elsewhere the signing keys can't be decrypted. Also save a password-protected backup of every signing
> key (product, keys tab) and keep it offline.

### Move to a new Windows server

1. Install the app on the new server, then run `Stop-Service EntitleForge`.
2. In the data folder, delete the files whose names start with `licenses.db`, and copy those of the old server there. Copy, don't
   move, so they get the folder's permissions. Leave `dp-keys` alone.
3. Run `Start-Service EntitleForge` and sign in. Two-factor codes don't work here, because `dp-keys` wasn't copied:
   [reset an Administrator](#reset-an-administrator), who can then turn it off for the others.
4. On each product's keys tab, restore each signing key from its backup. It keeps its number, so issued licenses and shipped apps
   keep working.
5. If email needs a password, enter the user name and password again under *Settings*, *Email*.

Use the same steps to turn a copy you ran from a console into a service: its key ring belongs to your account, not the service's.

Coming from Linux, copy `dp-keys` too, and skip steps 4 and 5.
