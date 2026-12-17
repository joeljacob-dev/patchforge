# Contributing to PATCHFORGE

Thank you for considering contributing to PATCHFORGE! This document describes how to set up your development environment, create packages, and submit changes.

## Development Setup

### Prerequisites

- Windows 10 version 19041 or later
- .NET 10 SDK
- Git
- Visual Studio 2022 or VS Code (optional)

### Clone the Repository

```bash
git clone https://github.com/joeljacob-dev/patchforge.git
cd patchforge
```

### Build

```bash
# Restore packages
dotnet restore PatchForge.slnx

# Build core library and tests
dotnet build src/PatchForge.Core/PatchForge.Core.csproj
dotnet build src/PatchForge.Tests/PatchForge.Tests.csproj

# Build WPF application
dotnet build src/PatchForge.App.Wpf/PatchForge.App.Wpf.csproj
```

### Run Tests

```bash
dotnet test src/PatchForge.Tests/PatchForge.Tests.csproj
```

### Run the Application

```bash
dotnet run --project src/PatchForge.App.Wpf/PatchForge.App.Wpf.csproj
```

## Project Structure

```
src/
├── PatchForge.Core/       # Core library (services, models, data, packaging, adapters)
├── PatchForge.App.Wpf/    # WPF desktop application (primary UI)
├── PatchForge.App.Avalonia/ # Avalonia PoC (alternative UI)
└── PatchForge.Tests/      # xUnit test project
```

## Core Services

| Service | Responsibility |
|---------|---------------|
| AppDiscoveryService | Discover installed applications (registry Uninstall keys) |
| ManifestValidator | Validate patch manifest schema and integrity |
| BackupManager | Content-addressed file snapshots |
| PatchHistoryStore | SQLite audit log |
| CompatibilityDetector | Version/OS compatibility matching |
| PatchEngine | Patch apply/rollback orchestration |
| JsonConfigurationPatcher | JSON configuration file patching |
| PackageSigningService | ECDSA-P256 signing and verification |
| PackageTrustService | Publisher trust level management |

## Packaging

### Patch Package Format (.pfpkg)

PATCHFORGE packages are ZIP files with the following structure:

```
manifest.json       — Patch manifest (target app, version, files, hooks)
metadata.json       — Package metadata (author, license, permissions, hash)
_package.json       — Package format descriptor (version, createdAt)
payload/            — Patch payload files
_signature.sig      — ECDSA-P256 signature (optional)
```

### Creating a Patch Manifest

```json
{
  "id": "patch-001",
  "name": "My Patch",
  "version": "1.0.0",
  "category": "customization",
  "description": "Description of what this patch does",
  "author": "Your Name",
  "targetAppId": "my-app",
  "targetAppName": "My Application",
  "minTargetVersion": "1.0.0",
  "maxTargetVersion": "2.0.0",
  "dependencies": [],
  "conflicts": [],
  "files": [
    {
      "relativePath": "config.json",
      "expectedHash": "sha256hex",
      "operation": "replace",
      "patchData": "base64encoded"
    }
  ],
  "hooks": [],
  "configSchema": null,
  "manifestHash": "sha256hex",
  "createdAt": "2026-01-01T00:00:00Z",
  "license": "MIT"
}
```

### Patch Categories

| Category | Description |
|----------|-------------|
| Customization | UI/theme/resource patches |
| FunctionalityExtension | API hooking patches |
| BinaryModification | On-disk PE patching |

### Creating a Package

```csharp
var writer = new ZipPackageWriter(signingService);
var packagePath = await writer.CreatePackageAsync(
    manifest, metadata, payloadFiles, outputDirectory, privateKeyPem);
```

## Repository Index Format

Community repositories publish a JSON index file:

```json
{
  "repositoryId": "my-repo",
  "name": "My Repository",
  "description": "Community patches",
  "author": "Publisher Name",
  "url": "https://github.com/user/repo",
  "indexVersion": "1",
  "packages": [
    {
      "packageId": "patch-001",
      "name": "My Patch",
      "version": "1.0.0",
      "category": "customization",
      "targetAppId": "my-app",
      "targetAppName": "My Application",
      "minTargetVersion": "1.0.0",
      "maxTargetVersion": "2.0.0",
      "author": "Publisher Name",
      "license": "MIT",
      "packageUrl": "https://github.com/user/repo/releases/download/v1.0.0/patch-001.pfpkg",
      "packageHash": "sha256hex",
      "signatureUrl": "https://github.com/user/repo/releases/download/v1.0.0/patch-001.pfpkg.sig",
      "signerKeyId": "base64keyid",
      "dependencies": [],
      "conflicts": [],
      "createdAt": "2026-01-01T00:00:00Z"
    }
  ],
  "lastUpdated": "2026-01-01T00:00:00Z"
}
```

## Testing

```bash
# Run all tests
dotnet test src/PatchForge.Tests/PatchForge.Tests.csproj

# Run specific test category
dotnet test src/PatchForge.Tests/PatchForge.Tests.csproj --filter "SecurityTests"
```

## Pull Request Expectations

1. Fork the repository and create a feature branch
2. Follow the coding conventions (C# 13, minimal comments, records for data models)
3. Add tests for new functionality
4. Ensure all existing tests pass
5. Update documentation if user-facing behavior changes
6. Submit a pull request with a clear description

## Code of Conduct

Be respectful and inclusive. Harassment and discrimination are not tolerated.

## License

MIT License. Contributions are licensed under the same terms.
