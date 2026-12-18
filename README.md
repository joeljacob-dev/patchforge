# PATCHFORGE

Windows-native application modification ecosystem inspired by Morphe's patch-management experience.

## Overview

PATCHFORGE lets users safely discover, select, configure, install, and roll back modifications to Windows applications. It supports three modification categories:

1. **Application customisation** — UI/theme tweaks (taskbar, explorer, window chrome)
2. **Application functionality extensions** — behaviour changes via API hooking
3. **Executable and library binary modifications** — on-disk PE patching

## Features

- **Application library** — discover installed Win32 desktop applications
- **Patch marketplace** — browse patches from configured community repositories
- **Patch discovery** — automatic discovery of patches compatible with installed apps
- **Patch selection and configuration** — simple mode with explicit user approval
- **Patch manifests** — JSON, version-aware, integrity-checked
- **Compatibility detection** — match patches against installed app version and OS build
- **Backup and rollback** — content-addressed file snapshots, one-click restore
- **Patch history** — immutable SQLite audit log of all operations
- **Community repository integration** — add/remove remote patch repositories (GitHub/GitLab/Codeberg)
- **Package signing** — ECDSA-P256 digital signatures on package hashes
- **Publisher trust model** — Official, Community Verified, Unknown, Revoked trust levels

## Technology

- **Language**: C# 13 / .NET 10
- **UI Framework**: WPF (Windows Presentation Foundation)
- **Database**: SQLite (Microsoft.Data.Sqlite + Entity Framework Core)
- **Manifests**: JSON (System.Text.Json)
- **Testing**: xUnit (166 tests)
- **Binary patching**: DeltaSharp (binary diff/patch), AsmResolver (PE read/write)
- **Plug-in model**: MEF + AssemblyLoadContext for adapter isolation
- **Code signing**: ECDSA-P256 (no custom cryptography)

## Installation

Download the latest installer from the [releases page](https://github.com/joeljacob-dev/patchforge/releases) and run it. No administrator privileges are required for standard installation (user-level install).

### System Requirements

- Windows 10 version 19041 or later
- .NET 10 runtime (included in installer)
- 2 GB RAM minimum
- 500 MB disk space

## First Use

1. Launch PATCHFORGE from the Start Menu
2. The Dashboard shows discovered applications and available patches
3. Browse the Repository to see available patches
4. Select a patch and click Install — you'll be shown a consent dialog before any changes are made
5. A backup is created automatically before any modification
6. Use the History view to roll back any patch

## Security

- All patches are cryptographically signed (ECDSA-P256)
- Publisher trust model: Official, Community Verified, Unknown, Revoked
- Unknown publishers require explicit user approval before installation
- Revoked publishers are blocked from installation
- No modification of DRM, licensing, authentication, anti-cheat, or application security controls
- Least-privilege execution; elevation prompted only when required

See [SECURITY.md](SECURITY.md) for details.

## Documentation

- [Installation](INSTALLATION.md) — Installer instructions, prerequisites, upgrade, uninstallation
- [User Guide](USER_GUIDE.md) — Dashboard, discovery, repositories, installation, profiles, history, rollback
- [Security](SECURITY.md) — Security model, package trust, publisher verification, signing
- [Contributing](CONTRIBUTING.md) — Development setup, repository index format, package creation
- [Release Process](RELEASE_PROCESS.md) — Versioning, build, test, signing, WinGet submission
- [Architecture](docs/ARCHITECTURE.md) — System design, layered architecture, adapter model

## License

MIT License. See [LICENSE](LICENSE) for details.

## Support

- Issues: https://github.com/joeljacob-dev/patchforge/issues
- Discussions: https://github.com/joeljacob-dev/patchforge/discussions
