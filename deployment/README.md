# Running EntitleForge Admin on a server

EntitleForge Admin runs as a Windows Service or under systemd on Linux. It is the same app: it detects how it was started.

| | Windows | Linux |
| --- | --- | --- |
| Runs as | Windows Service `EntitleForgeAdmin` | systemd service, `Type=notify` |
| Data folder | `C:\ProgramData\EntitleForge\Admin` (set by the installer) | `/Data`, unless `Admin:DataPath` says otherwise |
| Key ring (`dp-keys`) | Encrypted with DPAPI for the service's account | Not encrypted, so file permissions are its only protection |
| Log | Event Viewer, Application log, source `EntitleForge.Admin` | `journalctl` |

## Install on Windows

1. **On your development PC**, from the repository root, publish the app. This includes .NET, so the server doesn't need it:

   ```powershell
   dotnet publish src/EntitleForge.Admin -c Release -r win-x64 --self-contained -o C:\Temp\EntitleForgeAdmin
   ```

2. Copy that folder and `deployment\windows\Install-EntitleForgeAdmin.ps1` to the server.
3. **On the server**, in PowerShell opened with *Run as administrator*:

   ```powershell
   .\Install-EntitleForgeAdmin.ps1 -SourcePath C:\Temp\EntitleForgeAdmin
   ```

   If Windows blocks the script, run `Unblock-File .\Install-EntitleForgeAdmin.ps1` first.

   If it stops because a folder belongs to someone else, look at what is in that folder and who made it. Any user can create
   folders in `C:\ProgramData`, and would keep access to the licenses and signing keys. Move the folder away and run the script again.
   Only if you made it yourself, take it over for Administrators instead: `icacls <folder> /setowner *S-1-5-32-544 /T`.

4. **In a browser**, open <http://localhost:7080/Account/Setup> and create the first Administrator. It asks
   for the setup code in `C:\ProgramData\EntitleForge\Admin\entitleforge-setup.txt`. Open that file as an administrator, for example
   with `Get-Content` in the same PowerShell window. The file is deleted once the account exists.
   To do this from another computer, first [make the app reachable](#make-it-reachable-from-other-machines). The page works from
   anywhere, but use HTTPS: the code and the new password are sent through it.
5. After adding a product, save a backup of its signing key on the product's keys tab. See [Back up](#back-up) for why.

To **update**, repeat steps 1 to 3. Settings and data are kept.

## Settings on Windows

Edit `C:\Program Files\EntitleForge\Admin\appsettings.Production.json` as an administrator, then run
`Restart-Service EntitleForgeAdmin`. Don't edit `appsettings.json`: updates replace it.

Only administrators and the service can read the file, so the SMTP password can go in it, as `Email:Smtp:Password`. Don't use
the service's environment variables for that: any user of the server can read them in the registry.

## Make it reachable from other machines

The app only listens on `localhost` until you put a reverse proxy with HTTPS in front of it.

> **Set `Api:KnownProxies` first.** Through a proxy on the same machine, every visitor appears
> to come from this machine. If the proxy sends the headers below but isn't listed here, the portal and the API
> refuse its visitors. If it doesn't send them, the app can't tell those visitors from local ones, and HTTPS isn't enforced.

```json
"Api": {
  "KnownProxies": [ "127.0.0.1", "::1" ]
},
"Portal": {
  "PublicUrl": "https://licensing.example.com"
}
```

The proxy must send `X-Forwarded-For` and `X-Forwarded-Proto`, and allow WebSockets. nginx sends neither unless you configure it to.

`Portal:PublicUrl` is the address customers use. Sign-in emails link to it; without it they contain only the code.

## Reset an Administrator on Windows

In PowerShell opened with *Run as administrator*:

```powershell
& "$env:ProgramFiles\EntitleForge\Admin\EntitleForge.Admin.exe" --reset-admin <user>
```

## Back up

Stop the service, copy the whole data folder, and start it again.

> **On Windows, that copy alone can't be restored to another server.** The key ring only opens for this service on this
> installation of Windows. Elsewhere the signing keys can't be decrypted. Also save a password-protected backup of every signing
> key (product, keys tab) and keep it offline.

### Move to a new Windows server

1. Install the app on the new server, then run `Stop-Service EntitleForgeAdmin`.
2. In the data folder, delete the files whose names start with `licenses.db`, and copy those of the old server there. Copy, don't
   move, so they get the folder's permissions. Leave `dp-keys` alone.
3. Run `Start-Service EntitleForgeAdmin` and sign in.
4. On each product's keys tab, restore each signing key from its backup. It keeps its number, so issued licenses and shipped apps
   keep working.

Use the same steps to turn a copy you ran from a console into a service: its key ring belongs to your account, not the service's.

Coming from Linux, copy `dp-keys` too, and skip step 4.

## Remove from Windows

In PowerShell opened with *Run as administrator*:

```powershell
Stop-Service EntitleForgeAdmin
sc.exe delete EntitleForgeAdmin
```

This leaves the app and data folders. Don't delete the data folder without a backup of the signing keys.
