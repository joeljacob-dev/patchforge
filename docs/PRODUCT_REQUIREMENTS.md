# PRODUCT REQUIREMENTS — PATCHFORGE

## 1. Product vision
A Windows-native application modification ecosystem that lets users safely discover, select, configure, install, and roll back modifications to Windows applications. Inspired by Windhawk's marketplace experience and Morphe's patch-management concepts. Three modification categories: application customisation, functionality extensions, and executable/library binary modifications.

## 2. Target users
- Power users who want to customise Windows and applications
- IT pros managing application behaviour across fleets
- Developers creating and sharing patches

## 3. Functional requirements

### FR-01 Application library
- Discover installed Win32 and Store applications on the local machine
- Display app name, version, publisher, install path, executable
- Group apps by category; search and sort
- Detect which apps have available patches

### FR-02 Patch marketplace
- Browse patches from configured community repositories
- Search and filter patches by category, target app, popularity
- View patch details: description, version, compatibility, author, screenshots
- One-click install from marketplace

### FR-03 Patch discovery
- Automatic discovery of patches compatible with installed apps
- Notify user when new patch versions are available for installed apps
- Highlight patches targeting apps the user has installed

### FR-04 Patch selection and configuration
- Select individual patches to apply
- Configure patch options (user-tunable settings from manifest)
- Simple mode (recommended defaults) and expert mode (full selection)
- Multi-patch batch application with dependency resolution

### FR-05 Patch manifests
- JSON manifest schema, version-aware
- Declares target app(s), version range, dependencies, conflicts, files, hooks, config schema
- Integrity: SHA-256 of manifest and file anchors
- Manifests reviewed before install (transparency)

### FR-06 Compatibility detection
- Match patches against installed app version and OS build
- Declare patches as compatible / experimental / incompatible
- Block installation on incompatible targets with clear error
- Allow override (expert mode, with warning)

### FR-07 Backup and rollback
- Snapshot target files before any modification (content-addressed)
- One-click rollback to pre-patch state
- Remove in-memory hooks on rollback
- List available rollback points per app/patch

### FR-08 Patch history
- Audit log: every patch applied, reverted, or failed (timestamp, user, result)
- View history per app and globally
- Export history

### FR-09 Community repository integration
- Add/remove remote patch repositories (GitHub/GitLab/Codeberg URLs or JSON bundle manifests)
- Auto-update repository indexes
- Verify repository signatures (if signed)
- Submit patches to a repository (authoring path)

### FR-10 Security & integrity
- Verify patch integrity (hashes) before and after apply
- Digital signature verification for patches/repos (optional)
- Explicit user approval dialog before any modification
- No modification of DRM, licensing, authentication, anti-cheat, or application security controls
- Least-privilege execution; elevation prompted only when required

### FR-11 Three modification categories
1. Customisation: UI/resource patches (themes, colors, layout)
2. Functionality extensions: API hooking patches (behaviour changes)
3. Binary modifications: on-disk PE patching (executables/libraries)

## 4. Non-functional requirements

### NFR-01 Performance
- UI responsive (< 100ms frame, < 1s list load for 1000+ apps)
- Patch apply < 30s for typical file patches

### NFR-02 Reliability
- Failed patch apply must leave system in original state (atomic via backup)
- Rollback always restores exact pre-patch bytes

### NFR-03 Security
- No secrets or keys stored in plain text
- Patch adapters isolated (AssemblyLoadContext)
- No bypass of application security controls

### NFR-04 Maintainability
- Modular architecture; adapters independently versioned
- < 20% comment density (comments only where non-obvious)
- xUnit test coverage > 70% for core services

### NFR-05 Windows-native
- WinUI 3, .NET 10, Windows APIs
- Installable as standalone .exe or MSIX
- Winget distributable

## 5. Out of scope
- Bypassing DRM, licensing, authentication, anti-cheat
- Modifying system files outside user-authorised targets
- Kernel-mode drivers
- Mobile/macOS/Linux support (Windows only)

## 6. Success metrics (MVP)
- Install, browse, apply, and roll back one patch category end-to-end
- Library discovery of 50+ installed apps
- One community repository integrated
- < 5% crash rate on patch apply/rollback