# WINGET DISTRIBUTION — PATCHFORGE Phase 5

## Executive Summary

> **Superseded for v1.0.0:** the validated, submission-ready manifests are in [winget/manifests/p/PatchForge/PatchForge/1.0.0/](../winget/manifests/p/PatchForge/PatchForge/1.0.0/) (InstallerType `inno`, Scope `user`). The templates below are kept for reference only.

WinGet manifests are prepared as templates. **Actual release artifacts, URLs, publisher identities, and SHA-256 hashes must be obtained from actual builds before submission.** No values are fabricated in this document.

## WinGet Manifest Schema

PATCHFORGE distributes as a standalone EXE installer (Inno Setup). The WinGet manifest references the installer EXE.

### Manifest Template

```yaml
PackageIdentifier: PatchForge.PatchForge
PackageVersion: 1.0.0
PackageName: PATCHFORGE
Publisher: PatchForge Project
PackageUrl: https://github.com/joeljacob-dev/patchforge
License: MIT
ShortDescription: Windows-native application modification ecosystem
Description: |
  PATCHFORGE is a Windows-native application modification ecosystem that lets users
  safely discover, select, configure, install, and roll back modifications to Windows
  applications. Supports application customisation, functionality extensions, and
  executable/library binary modifications.
Homepage: https://github.com/joeljacob-dev/patchforge
LicenseUrl: https://github.com/joeljacob-dev/patchforge/blob/master/LICENSE

Installers:
  - Architecture: x64
    InstallerType: exe
    InstallerUrl: https://github.com/joeljacob-dev/patchforge/releases/download/v1.0.0/PatchForge-Setup-x64.exe
    InstallerSha256: PLACEHOLDER_REPLACE_WITH_ACTUAL_HASH
    Scope: machine
    InstallerSwitches:
      Silent: /SILENT
      SilentWithProgress: /SILENT
    InstallerSuccessCodes:
      - 0
      - 3010
    PackageFamilyName: PatchForgeProject.PatchForge_XXXXXXXX
    UpgradeBehavior: install

  - Architecture: x86
    InstallerType: exe
    InstallerUrl: https://github.com/joeljacob-dev/patchforge/releases/download/v1.0.0/PatchForge-Setup-x86.exe
    InstallerSha256: PLACEHOLDER_REPLACE_WITH_ACTUAL_HASH
    Scope: machine
    InstallerSwitches:
      Silent: /SILENT
      SilentWithProgress: /SILENT
    InstallerSuccessCodes:
      - 0
      - 3010
    PackageFamilyName: PatchForgeProject.PatchForge_XXXXXXXX
    UpgradeBehavior: install

  - Architecture: arm64
    InstallerType: exe
    InstallerUrl: https://github.com/joeljacob-dev/patchforge/releases/download/v1.0.0/PatchForge-Setup-arm64.exe
    InstallerSha256: PLACEHOLDER_REPLACE_WITH_ACTUAL_HASH
    Scope: machine
    InstallerSwitches:
      Silent: /SILENT
      SilentWithProgress: /SILENT
    InstallerSuccessCodes:
      - 0
      - 3010
    PackageFamilyName: PatchForgeProject.PatchForge_XXXXXXXX
    UpgradeBehavior: install
```

### Locale Template (en-US)

```yaml
PackageIdentifier: PatchForge.PatchForge
PackageVersion: 1.0.0
PackageLocale: en-US
Publisher: PatchForge Project
PublisherUrl: https://github.com/joeljacob-dev/patchforge
Author: PatchForge Project
PackageName: PATCHFORGE
PackageUrl: https://github.com/joeljacob-dev/patchforge
License: MIT
LicenseUrl: https://github.com/joeljacob-dev/patchforge/blob/master/LICENSE
Copyright: Copyright (c) 2026 PatchForge Project
ShortDescription: Windows-native application modification ecosystem
Description: |
  PATCHFORGE is a Windows-native application modification ecosystem that lets users
  safely discover, select, configure, install, and roll back modifications to Windows
  applications. Supports application customisation, functionality extensions, and
  executable/library binary modifications.
Homepage: https://github.com/joeljacob-dev/patchforge
Keywords:
  - patch
  - modification
  - windows
  - customization
  - ecosystem
ReleaseNotes: |
  Initial release of PATCHFORGE. Application modification ecosystem with:
  - Application library and discovery
  - Patch marketplace and selection
  - Patch manifests with version awareness
  - Compatibility detection
  - Backup and rollback
  - Patch history
  - Community repository integration
ReleaseNotesUrl: https://github.com/joeljacob-dev/patchforge/releases/tag/v1.0.0
```

## Required Steps for WinGet Submission

1. **Build release artifacts:**
   - Build PatchForge.App.Wpf in Release mode
   - Create Inno Setup installer (.exe)
   - Build for x64, x86, arm64 architectures

2. **Compute SHA-256 hashes:**
   ```powershell
   Get-FileHash PatchForge-Setup-x64.exe -Algorithm SHA256
   ```

3. **Create GitHub release:**
   - Tag: `v1.0.0`
   - Upload installer EXEs as release assets
   - Note the download URLs

4. **Fill in manifest placeholders:**
   - Replace `InstallerSha256` with actual hashes
   - Replace `InstallerUrl` with actual GitHub release asset URLs
   - Replace `PackageFamilyName` with actual MSIX package family name (if applicable)
   - Replace `Publisher` with actual publisher identity

5. **Submit to winget-pkgs repository:**
   - Fork https://github.com/microsoft/winget-pkgs
   - Create manifest at `manifests/p/PatchForge/PatchForge/1.0.0/`
   - Submit pull request
   - Wait for review and acceptance

## WinGet Manifest Validation

Validate manifests using the WinGet manifest validator:

```powershell
# Install wingetcreate tool
winget install Microsoft.WingetCreate

# Create and validate manifest
wingetcreate create --name "PATCHFORGE" --version 1.0.0 --publisher "PatchForge Project"
wingetvalidate validate manifests/p/PatchForge/PatchForge/1.0.0/
```

## Installation and Upgrade Behavior

| Behavior | Configuration |
|----------|---------------|
| Silent install | `/SILENT` (Inno Setup) |
| Silent with progress | `/SILENT` (same) |
| Silent uninstall | `/SILENT` (Inno Setup) |
| Upgrade | Re-run installer, replaces existing |
| Machine scope | Installs for all users |
| User scope | Installs for current user only |

## Capabilities Required

For standalone EXE installer, no special capabilities are required. The application requests:
- File system access to modify target applications
- Registry access for application discovery
- Network access for community repository integration

These are standard user-level operations and don't require elevated capabilities.

## Known Limitations

1. **No actual release artifacts exist yet** - This document is a template. Actual URLs, hashes, and publisher identity must be obtained from real builds.
2. **Publisher identity not established** - The publisher name "PatchForge Project" is a placeholder. Actual publisher identity must be established through code signing certificate or organization verification.
3. **Not submitted to winget-pkgs** - The manifest has not been submitted to the community repository. Submission requires a GitHub PR and maintainer approval.

## Next Steps

1. Build release artifacts in Release mode
2. Create Inno Setup installer
3. Compute SHA-256 hashes
4. Create GitHub release with assets
5. Fill in manifest template with actual values
6. Validate manifest with wingetvalidate
7. Submit PR to microsoft/winget-pkgs
