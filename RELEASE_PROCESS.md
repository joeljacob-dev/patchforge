# PATCHFORGE Release Process

## Overview

This document describes the process for creating and releasing PATCHFORGE versions.

## Versioning

PATCHFORGE uses [Semantic Versioning](https://semver.org/) (SemVer 2.0.0):

- **Major version** — Breaking changes to manifests, package format, or API
- **Minor version** — New features, backward-compatible changes
- **Patch version** — Bug fixes, security patches

Version format: `MAJOR.MINOR.PATCH` (e.g., `1.0.0`)

## Release Channels

| Channel | Stability | Audience |
|---------|-----------|----------|
| **Stable** | Production-ready | General users |
| **Beta** | Pre-release, feature-complete | Early adopters |
| **Alpha** | Pre-release, active development | Contributors |

## Build Process

### Prerequisites

- .NET 10 SDK
- Windows 10 SDK 10.0.19041 or later
- Inno Setup 6 (for Windows installer)
- Git

### Step 1: Create Release Branch

```bash
git checkout master
git pull
git checkout -b release/v1.0.0
```

### Step 2: Update Version

Update version in:
- `src/PatchForge.App.Wpf/PatchForge.App.Wpf.csproj` (if applicable)
- `src/PatchForge.Core/PatchForge.Core.csproj` (if applicable)
- Any assembly version attributes

### Step 3: Build

```bash
# Restore packages
dotnet restore PatchForge.slnx

# Build all projects
dotnet build PatchForge.slnx -c Release

# Run all tests
dotnet test src/PatchForge.Tests/PatchForge.Tests.csproj -c Release
```

### Step 4: Generate Installer (Inno Setup)

```bash
# Publish a self-contained build (the installer packages publish/win-x64)
dotnet publish src/PatchForge.App.Wpf/PatchForge.App.Wpf.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64

# Compile the Inno Setup script
iscc PatchForge-Setup.iss
```

This produces:
- `PatchForge-Setup-x64.exe`
- `PatchForge-Setup-x86.exe` (if configured)
- `PatchForge-Setup-arm64.exe` (if configured)

### Step 5: Generate SHA-256 Hashes

```powershell
# For each installer
Get-FileHash PatchForge-Setup-x64.exe -Algorithm SHA256
Get-FileHash PatchForge-Setup-x86.exe -Algorithm SHA256
```

### Step 6: Code Signing (Optional)

PATCHFORGE does not currently require a commercial code-signing certificate. The release pipeline is prepared so that code signing can be introduced later.

| Certificate Type | Use Case | Trust Level |
|-----------------|----------|-------------|
| Development | Local testing | None (self-signed) |
| Self-signed | Internal distribution | Limited (Windows SmartScreen warning) |
| Commercial | Public release | Full (Windows SmartScreen trusted) |

Do not claim that a self-signed application is equivalent to a publicly trusted signed application.

### Step 7: Create GitHub Release

The `Release` workflow (`.github/workflows/release.yml`) does this when a version tag is pushed:

1. Write `release/vX.Y.Z/RELEASE_NOTES.md` and merge it to `master` with the version bump.
2. Tag the merge commit and push the tag: `git tag vX.Y.Z` then `git push origin vX.Y.Z`
3. The workflow runs the tests, publishes the app, smoke-tests it, builds the installer and creates a **draft** release with `PatchForge-Setup-x64.exe`, its `.sha256` file and the release notes.
4. Check the draft on https://github.com/joeljacob-dev/patchforge/releases, then publish it.

### Step 8: Update WinGet Manifest

1. Fork https://github.com/microsoft/winget-pkgs
2. Create manifest at `manifests/p/PatchForge/PatchForge/1.0.0/`
3. Copy the validated manifests from `winget/manifests/` in this repo (run `winget validate --manifest <dir>` first)
4. Submit pull request
5. Wait for review and acceptance

### Step 8: Announce

- Create GitHub Release notes
- Post to community channels
- Update documentation

## Release Checklist

- [ ] All tests pass (166 tests)
- [ ] Security tests pass
- [ ] Installer builds successfully
- [ ] SHA-256 hashes generated
- [ ] GitHub release created
- [ ] WinGet manifest submitted (optional)
- [ ] Documentation updated
- [ ] Release notes written

## Rollback

If a release has critical issues:

1. Unpublish the GitHub release
2. Remove the WinGet manifest PR
3. Communicate to users
4. Create a patch release (e.g., `1.0.1`)

## Support Lifecycle

| Version | Status | Support Until |
|---------|--------|---------------|
| Latest | Supported | Indefinitely |
| Previous | Security fixes only | 6 months |
| Older | No support | N/A |
