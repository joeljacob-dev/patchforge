# SECURITY THREAT MODEL — PATCHFORGE Phase 5

## 1. Scope

PATCHFORGE manages application modifications for Windows desktop applications. This threat model covers the package signing, repository trust, installation, and distribution components introduced in Phase 5, alongside the existing Phase 1-4 Core library and WPF application.

## 2. Assets

| Asset | Description | Sensitivity |
|-------|-------------|-------------|
| Package files (.pfpkg) | ZIP containers with manifest, metadata, payload | High (modifies target apps) |
| Package signatures | Ed25519 digital signatures on package hashes | High (establishes trust) |
| Publisher keys | Ed25519 key pairs for package signing | Critical (compromise = trusted malicious packages) |
| Trust store | Publisher trust levels (Official/Community/Unknown/Revoked) | High |
| Repository index | JSON metadata for remote packages | Medium |
| Backup snapshots | Original file copies before modification | High (must be restorable) |
| Installation records | Audit trail of applied patches | Medium |
| Target applications | User applications being modified | High (must not be damaged) |

## 3. Trust Model

Four trust levels, mutually exclusive:

| Level | Description | Verification Required |
|-------|-------------|----------------------|
| **Official** | PATCHFORGE project-signed packages | Project signing key |
| **Community verified** | Community packages from verified publishers | Publisher signing key + identity verification |
| **Unknown** | Unsigned or unverified publisher packages | None — always flagged |
| **Revoked** | Previously trusted, now revoked | Revocation list check |

**Key principle:** A valid SHA-256 content hash does NOT imply trust. An unknown publisher with a valid hash is still "Unknown" and must be treated as untrusted until explicitly approved by the user.

### Separation of Concepts

| Concept | Purpose | Mechanism |
|---------|---------|-----------|
| Content hash | Detect accidental corruption or tampering | SHA-256 |
| Digital signature | Prove package originated from a specific publisher | Ed25519 |
| Publisher identity | Identify who signed the package | Ed25519 public key ID |
| Repository trust | Trust level of the repository source | Policy configuration |
| Compatibility status | Whether patch works with target app version | Version range matching |
| User approval | Explicit consent before modification | UI consent dialog |

## 4. Threat Model (STRIDE)

### Spoofing

| Threat | Asset | Impact | Mitigation |
|--------|-------|--------|------------|
| Malicious package impersonates official package | Package files | User installs malicious code | Ed25519 signature verification; publisher key must match known official key |
| Compromised community repo serves malicious packages | Repository index | User downloads malicious package | Package signature verification independent of repo source; repo trust level tracked separately |
| Publisher impersonation | Publisher identity | User trusts attacker's package | Ed25519 public key pinned per publisher; key rotation requires explicit user re-approval |

### Tampering

| Threat | Asset | Impact | Mitigation |
|--------|-------|--------|------------|
| Package modified in transit | .pfpkg file | Arbitrary code execution in target app | Ed25519 signature covers package content hash; any modification invalidates signature |
| Package substituted after download | Repository cache | User installs different package than expected | Package hash verified against repository index; signature covers hash |
| Archive path traversal | Payload files | Files written outside target directory | Path validation in ZipPackageReader; destination path checked against base directory |
| Decompression bomb | Payload files | Disk exhaustion, DoS | Maximum uncompressed size limit (100 MB); entry count limit (1000 entries) |
| Symbolic link in archive | Payload files | Files written to unexpected locations | Symlink entries rejected during extraction |
| Duplicate archive entries | Package metadata | Confusion about which entry wins | Duplicate entry detection in ValidateAsync |

### Repudiation

| Threat | Asset | Impact | Mitigation |
|--------|-------|--------|------------|
| Publisher denies signing a package | Package signatures | No accountability | Ed25519 signatures are non-repudiable with the publisher's public key |
| User denies approving installation | Installation records | No audit trail | SQLite history log with timestamps; immutable append-only entries |

### Information Disclosure

| Threat | Asset | Impact | Mitigation |
|--------|-------|--------|------------|
| Secrets in package metadata | PackageMetadata | Credential leak | No secrets stored in manifests; credentials never included in packages |
| Backup data exposed | Backup snapshots | Original files accessible | Backups stored in ACL-protected app data directory |
| Telemetry without consent | Application data | Privacy violation | No telemetry collected or transmitted |

### Denial of Service

| Threat | Asset | Impact | Mitigation |
|--------|-------|--------|------------|
| Oversized archive | Package reader | Disk/memory exhaustion | Max package size 100 MB; max 1000 entries; max uncompressed size 100 MB |
| Malformed ZIP | Package reader | Application crash | Try/catch around ZipFile.OpenRead; InvalidDataException handled |
| Interrupted installation | Target application | App left in broken state | Transactional installer with backup + rollback on any stage failure |
| Failed backup creation | Installation | No restore point | Installation aborted before any modification if backup fails |
| Failed rollback | Target application | Cannot recover from bad patch | Rollback failure logged; user notified; manual recovery instructions provided |

### Elevation of Privilege

| Threat | Asset | Impact | Mitigation |
|--------|-------|--------|------------|
| Patch modifies protected system files | Target application | System compromise | Patches only modify user-authorized target files; no system file modification |
| Native code injection | Target process | Arbitrary code execution | Functionality adapter restricted to expert mode; no unrestricted DLL injection |
| Concurrent package operations | Repository database | Corrupted state | SQLite with WAL mode; single-writer transaction per operation |

## 5. Security Controls Implemented

### Package Signing

- Ed25519 digital signatures (System.Security.Cryptography, no custom crypto)
- Signature covers SHA-256 content hash of package
- Signature stored as separate `.sig` file alongside package
- Public key distributed via repository index or out-of-band

### Package Validation

- Path traversal detection (.. and rooted paths rejected)
- Duplicate entry detection
- Executable file detection (.exe, .com, .bat, .cmd, .ps1, .vbs, .js, .sys)
- Maximum package size: 100 MB
- Maximum file count: 1000 entries
- Maximum uncompressed size: 100 MB (decompression bomb protection)
- Manifest integrity: SHA-256 hash match required
- Metadata integrity: PackageId presence required

### Trust Levels

- **Official**: Signed by PATCHFORGE project key
- **Community verified**: Signed by verified publisher key
- **Unknown**: Unsigned or unverified publisher — always flagged, explicit approval required
- **Revoked**: Publisher key revoked — packages blocked from installation

### Installation Safety

- Explicit user approval required before any modification (UI consent dialog)
- Backup created before any file modification
- Rollback restores exact pre-patch bytes
- Installation aborted if backup creation fails
- No silent dependency installation
- No bypass of DRM, licensing, authentication, anti-cheat

## 6. Security Boundaries

```
┌─────────────────────────────────────────────────────────────┐
│  User (trust decision)                                      │
│  • Explicit approval dialog before any modification         │
└─────────────────────────────────────────────────────────────┘
                          │
┌─────────────────────────────────────────────────────────────┐
│  WPF Application (user integrity)                           │
│  • UI consent dialogs                                       │
│  • Trust level display                                      │
│  • Repository management                                    │
└─────────────────────────────────────────────────────────────┘
                          │
┌─────────────────────────────────────────────────────────────┐
│  PatchForge.Core (user integrity)                           │
│  • Signature verification                                   │
│  • Trust model evaluation                                   │
│  • Transactional install with rollback                      │
│  • Backup creation and verification                         │
└─────────────────────────────────────────────────────────────┘
                          │
┌─────────────────────────────────────────────────────────────┐
│  Target Application (user integrity of target)              │
│  • Modified only with explicit approval                     │
│  • Restorable via backup                                    │
└─────────────────────────────────────────────────────────────┘
```

## 7. Trust Store Design

| Field | Description |
|-------|-------------|
| PublisherKeyId | Ed25519 public key identifier (base64) |
| PublisherName | Human-readable publisher name |
| TrustLevel | Official / CommunityVerified / Unknown / Revoked |
| TrustedSince | DateTime when trust was established |
| RevokedAt | DateTime when trust was revoked (if applicable) |
| RevocationReason | Reason for revocation |
| Source | How the key was obtained (out-of-band, repository, etc.) |

## 8. Data Classification

| Data | Classification | Protection |
|------|---------------|------------|
| Package signatures | Confidential | Integrity-verified (Ed25519) |
| Publisher keys | Critical | Private keys never stored by PATCHFORGE; public keys pinned |
| Trust store | Confidential | ACL-protected, integrity-checked |
| Backup snapshots | Confidential | ACL-protected, content-addressed |
| Installation history | Internal | Append-only SQLite audit log |
| Repository index | Internal | Integrity-verified via package signatures |

## 9. Remaining Risks (Accepted)

| Risk | Acceptance Rationale |
|------|---------------------|
| User may approve malicious package | Explicit user approval is the final control; PATCHFORGE cannot prevent informed user choice |
| Publisher key compromise | Key rotation and revocation mechanisms provided; users must re-approve on key change |
| Repository compromise | Package signatures independent of repository; compromised repo cannot serve malicious packages with valid signatures |
| Social engineering | Outside PATCHFORGE control; user education recommended |
