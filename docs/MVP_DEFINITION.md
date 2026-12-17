# MVP DEFINITION — PATCHFORGE

## Status
MVP core services complete. WPF UI shell pending (Phase 4).

## Scope
A minimal, working PATCHFORGE that demonstrates the core loop end-to-end for patch discovery, application, and rollback.

## In MVP (COMPLETE - Core Services)
1. **App library** — discover installed Win32 apps (registry Uninstall keys), display name/version/publisher/path
2. **Patch manifest** — JSON schema, validator, version-aware compatibility
3. **Patch categories** — customisation, functionality extension, binary modification
4. **Backup & rollback** — file snapshots before apply, one-click restore
5. **Patch history** — SQLite audit log (apply/revert/fail with timestamps)
6. **Explicit user approval** — consent dialog before any modification
7. **Integrity validation** — SHA-256 manifest + file anchor checks
8. **Package format** — .pfpkg ZIP container with manifest, metadata, payload
9. **Local repository** — import, list, search, remove, refresh, verify, duplicate detection
10. **Dependency management** — resolution, circular dep detection, conflict detection, ordering
11. **Transactional installation** — 11-stage workflow with rollback on failure
12. **Patch profiles** — Default, Minimal, Visual Customisation, Advanced, Custom
13. **xUnit tests** — 90 tests passing (core services, package format, repository, dependency, profile, installation)

## Out of MVP
- WPF UI shell views (Phase 4)
- Functionality extension native hooking bridge (C++ native bridge)
- Community repository integration (Phase 5)
- Simple/expert modes (MVP: single mode with explicit selection)
- VSS volume rollback (file snapshots only)
- Repo signature verification
- Packaging (MSIX/winget)
- Patch authoring UI

## Acceptance Criteria (MVP = Done)
- [x] Core library builds with `dotnet build`
- [x] All 90 tests pass with `dotnet test`
- [x] App discovery finds installed Win32 apps
- [x] Patch manifest validation (schema, integrity, compatibility)
- [x] Backup creation and rollback restores original state
- [x] Patch history audit log
- [x] Package creation, extraction, validation
- [x] Repository import, listing, search, removal
- [x] Dependency resolution with circular dep and conflict detection
- [x] Transactional installation with rollback on failure
- [x] Patch profile CRUD and enable/disable
- [ ] User launches WPF app
- [ ] App library shows installed Win32 apps
- [ ] User browses and applies patches
- [ ] User rolls back patches

## Definition of Done Per Story
- Code written per conventions (C#, minimal comments)
- Unit tests added
- Build clean (`dotnet build` no errors)
- Documented in PROJECT_STATE.md
