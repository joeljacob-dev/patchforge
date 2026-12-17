# REMOTE REPOSITORY RESEARCH — PATCHFORGE

## Overview

Remote repository support enables community patch sharing. Patches from remote repos are **untrusted until verified and explicitly approved**. No automatic installation from remote sources.

## Repository Model

### Static JSON Repository Index

A remote repository is a static JSON file hosted at a URL, containing package metadata and download links.

**Repository Index Format (`repository.json`):**
```json
{
  "repositoryId": "community-patches",
  "name": "Community Patch Repository",
  "description": "Community-maintained patches for Windows applications",
  "author": "PatchForge Community",
  "url": "https://github.com/patchforge/community-patches",
  "indexVersion": "1",
  "packages": [
    {
      "packageId": "winmerge-dark-mode",
      "name": "WinMerge Dark Mode",
      "version": "1.0.0",
      "category": "customization",
      "targetAppId": "WinMerge.2.16",
      "targetAppName": "WinMerge",
      "minTargetVersion": "2.16.0",
      "maxTargetVersion": "2.16.99",
      "author": "Community User",
      "license": "MIT",
      "packageUrl": "https://github.com/patchforge/community-patches/releases/download/v1.0.0/winmerge-dark-mode.pfpkg",
      "packageHash": "sha256:abc123...",
      "signatureUrl": "https://github.com/patchforge/community-patches/releases/download/v1.0.0/winmerge-dark-mode.pfpkg.sig",
      "dependencies": [],
      "conflicts": [],
      "createdAt": "2026-12-16T00:00:00Z"
    }
  ],
  "lastUpdated": "2026-12-16T00:00:00Z"
}
```

### Repository Discovery

1. **Manual URL entry** - User enters repository URL
2. **Known repositories** - Pre-configured list of trusted community repos
3. **Repository subscription** - RSS/Atom feed for repository updates

### Package Versioning

- **SemVer 2.0** - Major.Minor.Patch
- **Version constraints** - `>=1.0.0 <2.0.0`, `=1.5.*`, `*`
- **Pre-release tags** - `1.0.0-beta.1`, `1.0.0-rc.1`
- **Channel-based** - stable, beta, nightly

### Update Checking

1. **Polling** - Periodic check of repository index (configurable interval)
2. **ETag/Last-Modified** - HTTP conditional requests to avoid re-downloading unchanged indexes
3. **Notification** - User notified when new versions available for installed packages
4. **No auto-download** - User must explicitly approve downloads

### Source Provenance

| Mechanism | Description |
|-----------|-------------|
| HTTPS | All repository traffic over TLS 1.2+ |
| Package Hash | SHA-256 of .pfpkg file verified before import |
| Signature | Optional Ed25519 signature of package hash |
| Publisher Identity | GitHub user/org verified badge |
| Repository History | Git commit history for index changes |

### Signed Metadata

**Signature Format:**
```json
{
  "algorithm": "Ed25519",
  "keyId": "patchforge-community-key-2026",
  "signature": "base64encoded...",
  "signedData": "sha256:packagehash",
  "timestamp": "2026-12-16T00:00:00Z"
}
```

Verification:
1. Download signature file alongside package
2. Verify signature using publisher's public key
3. Verify package hash matches signed hash
4. Display publisher identity to user

### Repository Trust Policies

| Trust Level | Description | Allowed Operations |
|-------------|-------------|-------------------|
| Untrusted | Unknown publisher, no signature | View only, manual import with warnings |
| Verified | Signed metadata, known publisher | Import with user approval |
| Trusted | Verified + curated by PatchForge team | Import with reduced warnings |

### Security Controls

1. **No automatic execution** - Remote patches never installed without explicit user approval
2. **Sandbox preview** - Patch preview shown before installation
3. **Signature verification** - Unsigned packages flagged with warning
4. **Hash verification** - Package integrity verified before import
5. **Permission declaration** - Required permissions listed in manifest
6. **Rollback guarantee** - All remote patches can be rolled back

## Implementation Plan

### Phase 6a: Repository Index Model
- `RemoteRepository` model
- `RepositoryPackageInfo` model
- `RepositoryIndex` parser

### Phase 6b: Repository Client
- `IRemoteRepositoryClient` interface
- `HttpRemoteRepositoryClient` implementation
- ETag/Last-Modified support

### Phase 6c: Signature Verification
- `ISignatureVerifier` interface
- Ed25519 signature verification
- Public key management

### Phase 6d: Repository Management UI
- Add/remove repository URLs
- Repository status (trusted/untrusted)
- Update check and notification

## References

- [Windhawk](https://github.com/ramensoftware/windhawk) - Mod repository model
- [Morphe](https://github.com/MorpheApp/morphe-patches) - Patch bundle format
- [NuGet](https://docs.microsoft.com/nuget) - Package signing and verification
- [Sigstore](https://sigstore.dev) - Code signing transparency
- [The Update Framework (TUF)](https://theupdateframework.io) - Secure update framework
