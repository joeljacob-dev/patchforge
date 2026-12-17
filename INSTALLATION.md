# PATCHFORGE Installation

## Overview

PATCHFORGE is distributed as a standalone Windows executable installer created with Inno Setup. No administrator privileges are required for standard user-level installation.

## Prerequisites

- Windows 10 version 19041 (May 2020 Update) or later
- Windows 11
- 2 GB RAM minimum (4 GB recommended)
- 500 MB free disk space
- .NET 10 runtime (bundled with installer)

## Download

Download the latest installer from the [releases page](https://github.com/joeljacob-dev/patchforge/releases):

- `PatchForge-Setup-x64.exe` — 64-bit installer (recommended)
- `PatchForge-Setup-x86.exe` — 32-bit installer
- `PatchForge-Setup-arm64.exe` — ARM64 installer

## Installation

1. Run the downloaded `.exe` installer
2. Click **Install** (accept the license agreement)
3. Choose the installation directory (default: `%LOCALAPPDATA%\PatchForge`)
4. Choose whether to create a desktop shortcut
5. Click **Finish** to launch PATCHFORGE

The installer does not require administrator privileges for user-level installation. If you choose to install to `Program Files`, administrator privileges will be prompted.

## First Launch

When PATCHFORGE first launches:

1. The application creates its data directory at `%LOCALAPPDATA%\PatchForge\`
2. An empty SQLite database is created (`patchforge.db`)
3. The application discovers installed Win32 desktop applications (Microsoft Store apps are not yet supported)
4. The Dashboard displays discovered applications and available patches

## Data Locations

| Data | Location |
|------|----------|
| Application data | `%LOCALAPPDATA%\PatchForge\` |
| Database | `%LOCALAPPDATA%\PatchForge\patchforge.db` |
| Backups | `%LOCALAPPDATA%\PatchForge\Backups\` |
| Package repository | `%LOCALAPPDATA%\PatchForge\Repository\Packages\` |
| Settings | `%LOCALAPPDATA%\PatchForge\settings.json` |
| Logs | Console output (no file logging by default) |

## Upgrade

To upgrade PATCHFORGE:

1. Download the newer installer from the releases page
2. Run the installer — it will detect the existing installation
3. Click **Upgrade** to replace files while preserving user data
4. User data (database, backups, repositories, profiles, settings) is preserved

## Uninstallation

1. Open **Settings > Apps > Installed apps** (Windows 11) or **Control Panel > Programs and Features** (Windows 10)
2. Find **PATCHFORGE** in the list
3. Click **Uninstall**
4. The uninstaller removes program files but **preserves user data** (database, backups, repositories, profiles, settings)

To completely remove all data, manually delete `%LOCALAPPDATA%\PatchForge\` after uninstallation.

## Silent Installation

For automated deployment:

```cmd
# Silent install with default options
PatchForge-Setup-x64.exe /SILENT

# Silent install with no progress window
PatchForge-Setup-x64.exe /VERYSILENT

# Custom installation directory
PatchForge-Setup-x64.exe /SILENT /DIR="C:\Custom\Path\PatchForge"
```

## Troubleshooting

### Application won't start

- Ensure .NET 10 runtime is installed
- Check that Windows 10 version 19041 or later is running
- Run from command prompt to see error output: `PatchForge.App.Wpf.exe`

### Patches don't appear

- Ensure community repositories are added in Settings > Repository Manager
- Refresh repositories using the Refresh button
- Check network connectivity for remote repositories

### Rollback fails

- Verify backup files exist in `%LOCALAPPDATA%\PatchForge\Backups\`
- Check disk space and file permissions
- View error details in the History view

## Support

- Issues: https://github.com/joeljacob-dev/patchforge/issues
- Discussions: https://github.com/joeljacob-dev/patchforge/discussions
