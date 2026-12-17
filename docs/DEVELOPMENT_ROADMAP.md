# DEVELOPMENT ROADMAP — PATCHFORGE

## Phase 0 — Research & Planning (COMPLETE)
- [x] Investigate Windhawk, Morphe, binary patching libraries, plugin frameworks, app discovery, security/rollback
- [x] Evaluate licensing and technical feasibility
- [x] Product requirements, architecture, technology decisions, threat model, dependencies, skills, token config, roadmap, MVP

## Phase 1 — Core Scaffolding (COMPLETE)
- [x] .NET 10 solution structure (Core, App, Tests)
- [x] SQLite database schema (installed apps, patches, history, backups)
- [x] JSON patch manifest schema + validator
- [x] App discovery service (registry Uninstall keys)
- [x] xUnit test project setup
- [x] AGENTS.md with build/test commands

## Phase 2 — Patch Engine & Configuration Patching (COMPLETE)
- [x] Patch orchestrator (plan → backup → apply → record)
- [x] Backup manager (content-addressed snapshots)
- [x] Rollback service (restore files + remove hooks)
- [x] Compatibility detector (app version + OS build matching)
- [x] Integrity validation (SHA-256 before/after)
- [x] JSON configuration patching (preview/apply/rollback)
- [x] Binary patching (DeltaSharp integration)
- [x] Three adapters: CustomizationAdapter, FunctionalityAdapter, BinaryAdapter

## Phase 3 — Patch Repository & Package Management (COMPLETE)
- [x] Patch package format (.pfpkg ZIP container)
- [x] Local patch repository (import, list, search, remove, refresh, verify)
- [x] Dependency management (resolution, circular deps, conflicts, ordering)
- [x] Transactional package installation (11-stage workflow with rollback)
- [x] Patch profiles (Default, Minimal, Visual Customisation, Advanced, Custom)
- [x] Remote repository research (security model, trust policies, signing)
- [x] UI framework investigation (WPF PoC builds, Avalonia PoC builds, WinUI 3 blocked)

## Phase 4 — WPF UI Shell (NEXT)
- [x] WPF PoC project (builds successfully)
- [ ] Migrate PatchForge.App from WinUI 3 to WPF
- [ ] Implement WPF views: app library, patch marketplace, patch selection, history, settings
- [ ] Wire up DI container in WPF App.xaml.cs
- [ ] End-to-end integration testing

## Phase 5 — Community Repository Integration
- [ ] Add/remove remote repos (GitHub/GitLab/Codeberg)
- [ ] Repo index auto-update
- [ ] Repo signature verification
- [ ] Patch authoring/submission path

## Phase 6 — Hardening & Polish
- [ ] Security controls (signature verification, least privilege, audit log)
- [ ] Performance optimization
- [ ] Test coverage > 70%
- [ ] Packaging (MSIX + winget manifest)
- [ ] Documentation & contributor guidelines

## Milestones
- M1: Phase 1 complete — app discovery + manifest schema + tests
- M2: Phase 2 complete — patch engine + configuration patching + tests
- M3: Phase 3 complete — package repository + dependency management + profiles + tests
- M4: Phase 4 complete — usable WPF shell
- M5: Phase 6 complete — release candidate

## Estimated Effort
- Phase 1: 1-2 weeks (complete)
- Phase 2: 2 weeks (complete)
- Phase 3: 3-4 weeks (complete)
- Phase 4: 3-4 weeks
- Phase 5: 2 weeks
- Phase 6: 2 weeks

## Risks
- Native C++ hooking bridge stability (mitigate: isolate, rollback, restart target)
- PE patching edge cases (mitigate: AsmResolver + validation)
- WinUI 3 XamlCompiler environmental issue (mitigate: migrated to WPF)
