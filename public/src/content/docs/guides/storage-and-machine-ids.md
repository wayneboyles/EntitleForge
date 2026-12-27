---
title: License storage and machine IDs
description: Where the license is kept, how it is protected, and what a machine ID is based on.
---

## Where the license is kept

The active license is one encrypted file, `license.dat`, in a folder named after your product's code:

| System | Folder |
| --- | --- |
| Windows | `%ProgramData%\acme-ops` |
| Linux, systemd service with `StateDirectory=` | The folder systemd provides |
| Linux, running as root | `/var/lib/acme-ops` |
| Linux, any other account | `$XDG_DATA_HOME/acme-ops`, or `~/.local/share/acme-ops` |

To use another folder, set `StoragePath` in the [configuration](configuration.md). The app needs permission to write there. [`StorageLocation`](xref:EntitleForge.Hosting.LicenseService.StorageLocation) tells you the path in use.

### On a Linux server

Let systemd create the folder. It gives it to the service account, and it survives updates:

```ini
[Service]
User=acme-ops
StateDirectory=acme-ops
StateDirectoryMode=0700
ExecStart=/opt/acme-ops/AcmeOps
```

## How it is protected

The file only works on the machine where it was made. A copy on another machine can't be read, and the app there starts unlicensed.

- **Windows** encrypts it with DPAPI for the machine. Only SYSTEM, administrators and the account the app runs as can open the file.
- **Linux** encrypts it with a key made from the machine ID. Only the app's account can open the file.

This isn't a secret from an administrator of the machine. It doesn't need to be: the key inside is signed, so editing it makes it invalid.

You don't need to back up the file. After moving to a new server, enter the key again.

## Machine IDs

A machine ID looks like `XXXX-XXXX-XXXX-XXXX`. A customer sends it to you, or enters it in the customer portal, to get a key that only works on that machine.

```csharp
var id = license.Machine.Id.ToString();
```

It is a hash of the operating system's installation ID, mixed with your product's code. It reveals nothing about the machine, and each product shows a different one.

| System | Based on |
| --- | --- |
| Windows | The `MachineGuid` in the registry |
| Linux | `/etc/machine-id` |
| Anything else, or when those can't be read | The host name |

Reinstalling the operating system changes the machine ID. A key for the old ID then shows `WrongMachine`, and the customer needs a new one.

## Containers and cloned machines

> [!WARNING]
> A container often has no `/etc/machine-id`. The machine ID then comes from the host name, which usually changes each time the container is created. The license file becomes unreadable, and a machine-bound key stops working.

For containers:

- Keep the license folder on a volume.
- Give the container a fixed machine ID, for example by mounting a file at `/etc/machine-id`.
- Check [`Machine.IsStable`](xref:EntitleForge.Machines.MachineIdResult.IsStable). It is false when only the host name was found, and the app logs a warning.

Virtual machines cloned from one image can share an installation ID, and so a machine ID. Generate a new one as part of cloning, or use online checks if this matters to you.
