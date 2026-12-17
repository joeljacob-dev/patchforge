# PATCHFORGE User Guide

## Table of Contents

1. [Dashboard](#dashboard)
2. [Application Discovery](#application-discovery)
3. [Package Repositories](#package-repositories)
4. [Package Validation](#package-validation)
5. [Publisher Trust](#publisher-trust)
6. [Installation Workflow](#installation-workflow)
7. [Profiles](#profiles)
8. [History](#history)
9. [Rollback](#rollback)
10. [Settings](#settings)

---

## Dashboard

The Dashboard is the home screen showing:

- **Applications Discovered** — count of installed applications found on your system
- **Packages in Repository** — count of patches available in configured repositories
- **Installed Patches** — count of patches currently applied
- **Recent Activity** — list of recent installation operations with status (Success/Failed)

## Application Discovery

PATCHFORGE automatically discovers installed Windows applications by scanning:

- Registry Uninstall keys (HKLM and HKCU, including WOW6432Node)
- Appx/Store application packages

Discovered applications appear in the **Applications** view with:

- Application name, version, publisher
- Install path and executable path
- Whether it's a Store application

Discovery does not modify any applications — it only reads installed application metadata.

To refresh the application list, click **Refresh** in the Applications view.

## Package Repositories

PATCHFORGE patches are distributed through repositories. A repository is a collection of patch packages with an index file describing each patch.

### Adding a Repository

1. Navigate to **Repo Manager** in the sidebar
2. Click **Add Repository**
3. Enter:
   - **Name** — display name for the repository
   - **URL** — URL of the repository index (JSON)
   - **Type** — GitHub, GitLab, or Generic
   - **Trust Level** — Unknown, Trusted, Untrusted, or Revoked
4. Click **Add Repository**

### Repository Trust Levels

| Level | Meaning |
|-------|---------|
| **Official** | PATCHFORGE project-signed packages |
| **Trusted** | Community packages from verified publishers |
| **Unknown** | Unsigned or unverified publisher packages |
| **Revoked** | Previously trusted, now blocked |

### Refreshing Repositories

Click **Refresh** to check for new packages in all enabled repositories. The refresh process:

1. Downloads the repository index
2. Verifies package signatures (if signed)
3. Evaluates publisher trust
4. Adds new packages and updates existing ones

## Package Validation

Before any patch is installed, PATCHFORGE performs multiple validation checks:

1. **Manifest validation** — JSON schema, required fields, version format
2. **Integrity verification** — SHA-256 hash of package contents
3. **Signature verification** — ECDSA-P256 digital signature
4. **Compatibility check** — target app version and OS build match
5. **Trust evaluation** — publisher trust level check
6. **Conflict detection** — conflicts with other installed packages
7. **Dependency resolution** — required dependencies are available

Packages failing any check cannot be installed without explicit user override (expert mode).

## Publisher Trust

PATCHFORGE uses a publisher trust model to help you decide which patches to install:

- **Official** — Signed by the PATCHFORGE project key. Highest trust.
- **Community Verified** — Signed by a publisher you've marked as trusted.
- **Unknown** — Unsigned or from an unregistered publisher. Requires explicit approval.
- **Revoked** — Publisher's trust has been revoked. Blocked from installation.

### Establishing Publisher Trust

When you encounter a package from an unknown publisher:

1. The installation wizard shows the publisher name and key fingerprint
2. Review the publisher information before approving
3. Click **Approve** to install, or **Cancel** to reject
4. You can later change trust levels in Repo Manager > Set Trust Level

### Revoking Publisher Trust

If a publisher is compromised or you no longer trust them:

1. Navigate to **Repo Manager**
2. Select the repository or publisher
3. Click **Set Trust Level** > **Revoked**
4. Provide a revocation reason
5. All packages from that publisher are blocked

A valid signature does NOT automatically establish publisher trust. An unknown publisher with a valid signature still requires explicit approval.

## Installation Workflow

PATCHFORGE uses an 11-stage transactional installation process:

1. **Discovery** — Find the package in the repository
2. **Manifest Validation** — Validate JSON schema and required fields
3. **Integrity Verification** — Verify SHA-256 package hash
4. **Trust Evaluation** — Check publisher trust level and signature
5. **Compatibility Checking** — Verify target app version compatibility
6. **Dependency Resolution** — Resolve and order required dependencies
7. **Installation Preview** — Show what will be modified
8. **User Approval** — Explicit consent dialog (required)
9. **Backup Creation** — Snapshot target files before modification
10. **Installation** — Apply the patch
11. **Post-Installation Verification** — Verify files were modified correctly
12. **History Recording** — Record the operation in the audit log

### Installation Wizard

1. **Select Package** — Choose a patch from the repository
2. **Validate Package** — System validates manifest and integrity
3. **Check Compatibility** — System verifies target app compatibility
4. **Resolve Dependencies** — System resolves required dependencies
5. **Detect Conflicts** — System checks for conflicts with installed patches
6. **Present Plan** — Review what will be modified
7. **User Approval** — Explicit consent required (shown as a dialog)
8. **Backup Creation** — Original files are snapshotted
9. **Installation** — Patch is applied
10. **Verification** — Modified files are verified
11. **History** — Operation is recorded

At any stage, if validation fails, the process stops and no changes are made.

## Profiles

Profiles let you group patches and enable/disable them together.

### Built-in Profiles

| Profile | Description |
|---------|-------------|
| **Default** | Standard profile with recommended patches |
| **Minimal** | Only essential functionality patches, no visual changes |
| **Visual Customisation** | UI themes, colors, and visual customisations only |
| **Advanced** | All patch categories including binary modifications |

### Creating a Profile

1. Navigate to **Profiles** in the sidebar
2. Click **Create Profile**
3. Enter name, select type, and optional description
4. Click **Create**

### Managing Packages in a Profile

1. Select a profile from the list
2. Click **Enable Package** to add a patch to the profile
3. Click **Disable Package** to remove a patch from the profile
4. Built-in profiles cannot be deleted

### Applying a Profile

Click **Apply Profile** to see which packages are enabled/disabled for that profile. Profile application coordinates with the installation workflow for each enabled package.

## History

The History view shows an audit log of all patch operations:

- Patch name and target application
- Operation type (Apply, Rollback, Update)
- Success or failure status
- Timestamp
- Error message (if failed)
- Affected files

## Rollback

Rollback restores an application to its pre-patch state:

1. Navigate to **History**
2. Select a successful installation
3. Click **Rollback**
4. Confirm the rollback

Rollback:
- Restores original file bytes from backup
- Removes in-memory hooks (for functionality patches)
- Records the rollback in history
- Does not delete the backup (for re-application if needed)

If rollback itself fails, the error is reported prominently and recovery information is preserved.

## Settings

Configure PATCHFORGE behavior:

- **Theme** — Light or Dark mode
- **Repository Path** — Location for package repository storage
- **Backup Path** — Location for backup snapshots
- **Auto-refresh** — Automatically check for repository updates

Theme changes take effect immediately. Repository and backup paths can be changed at any time; existing data is not moved.

## Safety Rules

PATCHFORGE never:

- Modifies DRM, licensing, authentication, anti-cheat, or application security controls
- Installs packages without explicit user approval
- Silently installs dependencies
- Modifies system files outside user-authorized targets
- Collects or transmits telemetry without consent

PATCHFORGE always:

- Creates backups before modifications
- Verifies package integrity before installation
- Requires explicit user approval
- Records all operations in an audit log
- Provides rollback capability
