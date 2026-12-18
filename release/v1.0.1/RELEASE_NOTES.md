# PATCHFORGE v1.0.1

A fix release. It makes installs and rollbacks safe to rely on, and makes package signature checks real.

**Correction to the v1.0.0 notes:** v1.0.0 said package signatures were verified on install. They were not. The wizard applied patches through a path that skipped the signature and trust checks. v1.0.1 fixes this, and every install now goes through the checks described below.

## Installs

Every patch now goes through one installer, in this order:

1. The package is checked: its manifest, its archive, and a SHA-256 hash for every file it carries.
2. Its signature is checked against the publisher's registered public key.
3. The app must be installed, and every dependency must already be installed for it.
4. You see the plan and approve it.
5. Original files are backed up, the changes are written, and each changed file is checked on disk.

If any step fails after files start changing, the changes are undone automatically and the failure is recorded in History.

- Files are written in full or not at all, so an interrupted install doesn't leave a half-written file.
- A patch can only change files inside the app's install folder.
- A patch can't change a file that another installed patch already changed.
- Patches can't replace executables.
- Patches that hook into a running app are refused. The native bridge they need doesn't exist yet.
- A package that is already installed can't be installed a second time.

## Rollback

- **History → Roll back** now undoes a whole installation. Changed files are restored, and files the patch created are deleted.
- Fixed: if a file's contents matched an earlier backup, no backup was recorded for the new patch, so rolling that patch back found nothing to restore.
- Fixed: two backups of the same file made within one second overwrote each other.

## Signatures and trust

- Signatures are checked against the publisher's registered public key. A public key is only accepted if it matches the publisher's key ID.
- A signed package whose signature doesn't verify is blocked, even if you approve it.
- A signed package from a publisher with no registered key is treated as **Unknown** and needs your approval.

## Upgrading from 1.0.0

Install over 1.0.0. Your patch history, backups and settings are kept, and the database is upgraded on first launch.

## Known limitations

- There is no screen yet for registering a publisher's public key. Until there is, signed packages show as **Unknown** and need approval.
- Signed packages from remote repositories can't be verified yet. They are blocked rather than installed unchecked.

## Installation

1. Download `PatchForge-Setup-x64.exe` below.
2. Run it. You don't need administrator rights. It installs for your user only, under `%LOCALAPPDATA%\Programs\PatchForge`, and includes the .NET runtime.

The installer isn't code-signed yet, so Windows SmartScreen may warn that the app is unrecognized. To check your download, compare its SHA-256 hash with the attached `PatchForge-Setup-x64.exe.sha256` file:

```powershell
Get-FileHash PatchForge-Setup-x64.exe -Algorithm SHA256
```

## Requirements

- Windows 10 version 2004 (build 19041) or later, x64

## Support

- Issues: https://github.com/joeljacob-dev/patchforge/issues
