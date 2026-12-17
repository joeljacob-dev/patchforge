# DECISIONS — PATCHFORGE

## D1: Language & runtime — C# / .NET 10
**Decision**: Primary application in C# targeting .NET 10.
**Rationale**: Preferred per tech policy; Windows-native; WinUI 3 first-class support; rich ecosystem for PE parsing (AsmResolver, PeNet), SQLite, JSON; xUnit integration.
**Alternatives considered**: C++ (too much manual memory management for a UI app), Rust (great for native bridge but not preferred for UI), Python (not Windows-native first-class).
**Status**: Proposed

## D2: UI framework — WPF (WinUI 3 blocked)
**Decision**: WPF for the desktop shell. WinUI 3 is blocked by environmental XamlCompiler issue.
**Rationale**: WinUI 3 XamlCompiler fails across all tested SDK combinations (Windows App SDK 1.3-1.6 with .NET 6, 8, 9, 10). WPF builds reliably, is Windows-native, mature, and has full Win32/registry access. Avalonia PoC also builds successfully as a cross-platform alternative.
**Alternatives considered**: WinUI 3 (blocked), Avalonia (viable but smaller ecosystem), Windows Forms (too legacy).
**Status**: Approved — WPF selected for Phase 4 implementation

## D3: UI framework alternative — Avalonia
**Decision**: Avalonia as cross-platform alternative if needed.
**Rationale**: Avalonia PoC builds successfully, modern XAML, active development, Fluent theme available.
**Status**: Alternative — not selected for initial implementation

## D3: Database — SQLite
**Decision**: SQLite for local metadata (installed patches, history, app library index).
**Rationale**: Zero-config, serverless, file-based, .NET 10 support via Microsoft.Data.Sqlite, preferred per tech policy.
**Alternatives considered**: SQL Server Express (overhead), PostgreSQL (server), JSON files (no querying).
**Status**: Proposed

## D4: Manifest format — JSON
**Decision**: JSON for patch manifests.
**Rationale**: Human-editable, .NET System.Text.Json native, preferred per tech policy, easy to diff in version control.
**Alternatives considered**: YAML (not built-in), XML (verbose), TOML (less .NET support).
**Status**: Proposed

## D5: Plug-in model — MEF + AssemblyLoadContext
**Decision**: MEF for discovery/composition; custom AssemblyLoadContext per adapter for isolation.
**Rationale**: Windows-native .NET extensibility model, declarative exports/imports, assembly isolation enables hot-reload and unload of faulty adapters.
**Alternatives considered**: MAF/System.AddIn (heavy, legacy), simple Assembly.LoadFrom (no isolation), Roslyn scripting (security surface).
**Status**: Proposed

## D6: Binary patching — DeltaSharp + AsmResolver/PeNet
**Decision**: DeltaSharp for binary diff/patch; AsmResolver or PeNet for PE reading/writing.
**Rationale**: .NET-native (C#), MIT/permissive licenses, .NET 10 compatible, binary diff reduces patch size, PE libraries handle executable modifications.
**Alternatives considered**: C++ PE libraries (would violate C++-only-when-necessary), writing our own PE parser (high risk).
**Status**: Proposed

## D7: Runtime hooking — C++ native bridge (Detours/SlimDetours pattern)
**Decision**: Minimal C++ DLL for process injection + function hooking, called from C# via PInvoke/IPC.
**Rationale**: Managed code cannot reliably patch native machine code in remote processes; C++ is necessary here (one of the "C++ only when necessary" cases).
**Alternatives considered**: Reloaded.Hooks (managed, but less mature for remote process injection), detours.net (unmaintained), writing pure C# detour (unsafe, complex).
**Status**: Proposed

## D8: App discovery — Registry Uninstall keys + Appx/MSIX enumeration
**Decision**: Query HKLM/HKCU `Software\Microsoft\Windows\CurrentVersion\Uninstall` (including WOW6432Node) for Win32; enumerate Appx packages for Store apps.
**Rationale**: Reliable, documented, no admin required for HKCU, matches what "Programs and Features" shows. Avoid Win32_Product (triggers MSI reconfiguration, slow).
**Alternatives considered**: WMI Win32_Product (avoid — triggers consistency checks), shell:AppsFolder (UI-only, unreliable), WinGet (not all apps registered).
**Status**: Proposed

## D9: Backup & rollback — File snapshots + optional VSS
**Decision**: Content-addressed file snapshots (SHA-256 → file copy) per patch run; optional Volume Shadow Copy for volume-level rollback points.
**Rationale**: Reliable file-level restore, works on all Windows editions, VSS provides atomic volume snapshots where available.
**Alternatives considered**: System Restore (too coarse, system-level), full disk imaging (too heavy).
**Status**: Proposed

## D10: Licensing approach — MIT or Apache-2.0 for PATCHFORGE; study GPL references without copying
**Decision**: PATCHFORGE released under MIT or Apache-2.0. Study Windhawk/Morphe (GPL-3.0) architecture only — do not copy GPL code.
**Rationale**: Avoids GPL copyleft contamination; permissive license aligns with £0 budget open ecosystem; reference GPL projects for concepts only.
**Alternatives considered**: GPL-3.0 (would force derivative works to be GPL — restrictive).
**Status**: Proposed

## D11: AI model policy — Auto Free default
**Decision**: Auto Free for routine engineering; Nemotron Ultra only for complex reasoning with explicit need; no paid models.
**Rationale**: £0 budget; policy compliance.
**Status**: Proposed

## Open decisions (need user input)
- None blocking. All above are proposed pending approval.