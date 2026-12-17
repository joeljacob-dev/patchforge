# PATCHFORGE Security

## Security Model

PATCHFORGE is designed with security as a first-class concern. The application modifies other software on your system, so trust boundaries and verification are critical.

## Core Security Principles

1. **No silent modifications** — Every patch requires explicit user approval
2. **Always backup first** — Original files are snapshotted before any modification
3. **Always verify integrity** — SHA-256 hashes and ECDSA-P256 signatures are checked
4. **Least privilege** — Runs as standard user; elevation only when required
5. **No security bypass** — Patches targeting DRM, licensing, authentication, anti-cheat are rejected
6. **Full audit trail** — Every operation is recorded in an immutable SQLite log

## Package Trust Model

PATCHFORGE uses a four-level publisher trust model:

| Level | Description | Verification |
|-------|-------------|-------------|
| **Official** | PATCHFORGE project-signed packages | Project signing key |
| **Community Verified** | Community packages from verified publishers | Publisher signing key + identity |
| **Unknown** | Unsigned or unverified publisher packages | None — always flagged |
| **Revoked** | Previously trusted, now revoked | Revocation list check |

### Key Separation

| Concept | Mechanism | Purpose |
|---------|-----------|---------|
| Content hash | SHA-256 | Detect accidental corruption or tampering |
| Digital signature | ECDSA-P256 | Prove package originated from a specific publisher |
| Publisher identity | Ed25519/ECDSA public key | Identify who signed the package |
| Repository trust | Policy configuration | Trust level of the repository source |
| Compatibility status | Version range matching | Whether patch works with target app |
| User approval | UI consent dialog | Explicit consent before modification |

### Trust Establishment Workflow

1. User discovers a package from a repository
2. Package signature is verified against the publisher's public key
3. Publisher trust level is evaluated (Official, Community Verified, Unknown, Revoked)
4. If Unknown, user is shown publisher name and key fingerprint
5. User explicitly approves or rejects the installation
6. Trust decision is recorded for future packages from the same publisher

**Important:** A valid SHA-256 hash does NOT imply trust. An unknown publisher with a valid hash still requires explicit approval.

## Package Signing

### Algorithm

- **ECDSA** on NIST P-256 curve
- SHA-256 for message digest
- PEM-encoded keys
- No custom cryptography — uses .NET `ECDsa` class

### Key Management

- **Private keys** — Never stored by PATCHFORGE. Publishers keep their own private keys.
- **Public keys** — Distributed via repository index or out-of-band
- **Key ID** — SHA-256 hash of the public key, base64-encoded

### Signing Process

1. Publisher generates an ECDSA-P256 key pair
2. Publisher computes SHA-256 hash of the package file
3. Publisher signs the hash with their private key
4. Signature is embedded in the package as `_signature.sig`
5. Publisher distributes the package and public key

### Verification Process

1. PATCHFORGE computes SHA-256 hash of the package
2. PATCHFORGE verifies the ECDSA signature using the publisher's public key
3. If valid, the package is considered authentic
4. If invalid, installation is blocked

## Repository Trust

Repositories are assigned trust levels:

- **Trusted** — Repository is known and verified
- **Untrusted** — Repository source is unknown
- **Revoked** — Repository has been compromised

Repository trust is independent of package trust. A package from an untrusted repository can still be installed if it has a valid signature from a trusted publisher.

## Adversarial Security

### Threats and Mitigations

| Threat | Mitigation |
|--------|------------|
| Package tampering in transit | ECDSA-P256 signature verification |
| Package substitution | SHA-256 hash verification against index |
| Publisher impersonation | Public key pinned per publisher |
| Malicious manifests | Schema validation, required fields check |
| Archive path traversal | Path validation in ZIP reader |
| Oversized archives | 100 MB maximum package size |
| Decompression bombs | 100 MB maximum uncompressed size |
| Symbolic links in archives | Symlink entries rejected |
| Duplicate archive entries | Duplicate entry detection |
| Interrupted installation | Transactional rollback to pre-patch state |
| Failed backup creation | Installation aborted before modification |
| Failed rollback | Error reported prominently; recovery info preserved |
| Concurrent operations | SQLite single-writer transactions |

### What PATCHFORGE Does NOT Do

- Does not bypass DRM, licensing, authentication, anti-cheat
- Does not modify system files outside user-authorized targets
- Does not run kernel-mode drivers
- Does not collect or transmit telemetry
- Does not automatically execute downloaded packages
- Does not silently trust repositories because they are hosted on GitHub

## Vulnerability Reporting

Report security issues to: https://github.com/joeljacob-dev/patchforge/security

Please include:
- Description of the vulnerability
- Steps to reproduce
- Affected versions
- Potential impact
- Suggested mitigation (if any)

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

PATCHFORGE runs with user privileges. It does not elevate unless required for writing to protected locations, and even then only with explicit UAC prompt.

## Known Limitations

- User may approve a malicious package — explicit user approval is the final control
- Publisher key compromise — key rotation and revocation mechanisms provided
- Repository compromise — package signatures are independent of repository
- Social engineering — outside PATCHFORGE control
