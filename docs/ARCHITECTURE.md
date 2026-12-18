# PATCHFORGE Architecture

## Overview

PATCHFORGE is a Windows-native application modification ecosystem built with C#/.NET 10 and WPF. The architecture follows a modular, layered design with independent patch adapters, interface-based services, and explicit user approval for all modifications.

## Layered Architecture

```
┌─────────────────────────────────────────────────────────────┐
│  Presentation Layer (WPF)                                   │
│  • App library / marketplace / discovery                    │
│  • Patch selection & configuration                          │
│  • Patch history, backup/rollback UI                        │
│  • Community repository browser                             │
│  • Patch profiles                                           │
└─────────────────────────────────────────────────────────────┘
┌─────────────────────────────────────────────────────────────┐
│  Application Layer (C# services)                            │
│  • LibraryService — installed-app discovery                 │
│  • MarketplaceService — repo indexing + downloads           │
│  • PackageInstaller — verify, apply, roll back packages     │
│  • ManifestValidator — schema + integrity checks            │
│  • CompatibilityDetector — version/OS/app matching          │
│  • BackupManager — file snapshots + rollback                │
|  • HistoryStore — SQLite audit log                          │
│  • SecurityGate — signature verification, approval          │
│  • ConfigurationPatcher — JSON config patching              │
│  • PackageSigningService — ECDSA-P256 signing/verification  │
│  • PackageTrustService — Publisher trust management         │
└─────────────────────────────────────────────────────────────┘
┌─────────────────────────────────────────────────────────────┐
│  Packaging Layer                                            │
│  • ZipPackageReader/Writer — .pfpkg ZIP container           │
│  • LocalPatchRepository — import, index, search, verify     │
│  • DependencyResolver — resolution, conflicts, ordering     │
│  • TransactionalPackageInstaller — 11-stage install         │
│  • PatchProfileManager — named profiles                     │
│  • RemoteRepositoryService — remote repo integration        │
└─────────────────────────────────────────────────────────────┘
┌─────────────────────────────────────────────────────────────┐
│  Adapter Layer (MEF plug-ins, isolated AssemblyLoadContext) │
│  • CustomizationAdapter — UI/resource patches               │
│  • FunctionalityAdapter — API hooking (native bridge)       │
│  • BinaryAdapter — on-disk PE patching                      │
└─────────────────────────────────────────────────────────────┘
┌─────────────────────────────────────────────────────────────┐
│  Native Bridge (C++ DLL, per-target-process)                │
│  • Injection + function hooking (Detours-style)             │
│  • Trampoline management                                    │
└─────────────────────────────────────────────────────────────┘
┌─────────────────────────────────────────────────────────────┐
│  Data Layer (SQLite + JSON + file system)                   │
│  • Patch manifests (JSON)                                   │
│  • Package manifests (JSON)                                 │
│  • Package metadata (JSON)                                  │
│  • Repository indexes (JSON)                                │
│  • Installed patch state (SQLite)                           │
│  • Backup snapshots (file copies, content-addressed)        │
│  • Patch history audit log (SQLite)                         │
│  • Package index (SQLite)                                   │
│  • Patch profiles (SQLite)                                  │
│  • Publisher trusts (SQLite)                                │
│  • Remote repositories (SQLite)                             │
└─────────────────────────────────────────────────────────────┘
```

## Data Flow (Apply Patch)

```
User selects patch
    │
    ▼
ManifestValidator checks schema & signature
    │
    ▼
CompatibilityDetector checks target version/OS
    │
    ▼
BackupManager snapshots target files
    │
    ▼
TransactionalPackageInstaller plans every file change, then writes it
    │
    ▼
Files replaced, patched or deleted (hook patches are refused for now)
    │
    ▼
HistoryStore records operation
    │
    ▼
UI confirms success with rollback option
```

## Key Components

### Services

| Service | Responsibility |
|---------|---------------|
| AppDiscoveryService | Registry Uninstall keys + Appx enumeration |
| ManifestValidator | JSON manifest schema + integrity validation |
| BackupManager | Content-addressed file snapshots |
| PatchHistoryStore | SQLite audit log (append-only) |
| CompatibilityDetector | Version/OS compatibility matching |
| TransactionalPackageInstaller | The only apply path: verify, back up, apply, verify, record; rollback |
| JsonConfigurationPatcher | JSON config file preview/apply/rollback |
| PackageSigningService | ECDSA-P256 key generation/signing/verification |
| PackageTrustService | Publisher trust level management |

### Packaging

| Component | Responsibility |
|-----------|---------------|
| ZipPackageReader | Read/validate .pfpkg ZIP containers |
| ZipPackageWriter | Create signed .pfpkg packages |
| LocalPatchRepository | Import, index, search, verify, remove packages |
| DependencyResolver | Resolve patch dependencies, detect cycles/conflicts |
| TransactionalPackageInstaller | 11-stage install with rollback |
| PatchProfileManager | Named profiles, enable/disable patches |
| RemoteRepositoryService | Remote repo integration (GitHub/GitLab/Generic) |

### Data Entities

| Entity | Description |
|--------|-------------|
| InstalledApp | Discovered application metadata |
| PatchManifest | Patch declaration (target, version, files, hooks) |
| PatchFile | File to modify (path, hash, operation, patch data) |
| PatchHook | API hook declaration (module, function, type) |
| PackageMetadata | Package metadata (author, license, permissions, hash) |
| PackageIndex | Indexed package in local repository |
| PatchProfile | Named group of enabled/disabled packages |
| PatchHistory | Audit log entry (operation, timestamp, result) |
| BackupSnapshot | Content-addressed file backup |
| PublisherTrust | Publisher key trust level |
| RemoteRepository | Remote repository configuration |

## Design Principles

- **Modular**: Adapters are independent; add/remove without rebuilding host
- **Version-aware**: Manifests declare compatible target version ranges
- **Explicit approval**: No patch applies without user consent showing what will change
- **Backup + rollback**: Every modification is reversible
- **Integrity validation**: Manifest + file hashes verified before/after apply
- **Least privilege**: Runs with user privileges; elevation only when required
- **No security bypass**: DRM, licensing, authentication, anti-cheat are out of scope

## Security Boundaries

```
User (trust decision)
    │
WPF Application (user integrity)
    │
PatchForge.Core (user integrity)
    │
Target Application (user integrity of target)
```

## Build Configuration

| Target Framework | Status |
|-----------------|--------|
| net8.0-windows10.0.19041.0 | Builds |
| net9.0-windows10.0.19041.0 | Builds |
| net10.0-windows10.0.19041.0 | Builds |

## Known Issues

- WinUI 3 App blocked by environmental XamlCompiler issue. WPF is the primary UI.
- SQLitePCLRaw vulnerability warning (GHSA-2m69-gcr7-jv3q) — upstream, monitor for fix.
