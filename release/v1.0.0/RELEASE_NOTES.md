# PATCHFORGE v1.0.0

First public release of PATCHFORGE, a Windows-native application modification ecosystem for application customisation, functionality extensions, and executable/library binary modifications.

## What's included

- **Application library**: discovers installed Win32 desktop applications from the Windows uninstall registry (Microsoft Store apps are not yet supported)
- **Patch repository**: import, browse, search and validate patch packages (`.pfpkg`)
- **Patch manifests**: JSON, version-aware and integrity-checked
- **Compatibility detection**: application version and OS build matching
- **Backup & rollback**: content-addressed snapshots of original files before any modification, with one-click restore
- **Patch history**: SQLite audit log of every applied and rolled-back patch
- **Patch profiles**: named sets of enabled/disabled patches
- **Community repositories**: add and remove remote HTTPS patch repositories
- **Explicit user approval**: a consent step before any modification is applied

## Installation

1. Download `PatchForge-Setup-x64.exe` below.
2. Run the installer. No administrator rights are needed: it installs per user to `%LOCALAPPDATA%\Programs\PatchForge`, and the .NET runtime is bundled.
3. Launch PATCHFORGE from the Start Menu.
4. Add patch repositories under **Repo Manager**, then browse, select and apply patches.

The installer is not code-signed yet, so Windows SmartScreen may show an "unrecognized app" warning. Verify the download against the SHA-256 below.

**SHA-256** `PatchForge-Setup-x64.exe`:
`01C55F5BE2300BDC6DAED2DA0062E9D19248B178E8629248E8B41727A205479F`

## Security model

- Packages can be signed with ECDSA P-256; signatures are verified on install.
- Publisher trust levels: Official, Community Verified, Unknown, Revoked. Unsigned packages and unknown publishers are treated as **Unknown** and need explicit approval; revoked publishers are blocked.
- Remote repositories and package downloads are HTTPS-only, with a package size limit.
- Runs without elevation.
- Project policy: PATCHFORGE is not for modifying DRM, licensing, authentication, anti-cheat or other application security controls.

## Requirements

- Windows 10 version 2004 (build 19041) or later, x64

## Support

- Issues: https://github.com/joeljacob-dev/patchforge/issues
- Discussions: https://github.com/joeljacob-dev/patchforge/discussions
