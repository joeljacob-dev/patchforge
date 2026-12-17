# TECHNOLOGY DECISIONS — PATCHFORGE

This document expands on docs/DECISIONS.md with the detailed technology evaluation.

## Selected stack

| Layer | Technology | License | Notes |
|-------|-----------|---------|-------|
| Language | C# 13 / .NET 10 | MIT/Roslyn | Preferred per tech policy |
| UI | WinUI 3 | MIT | Windows-native desktop |
| Database | SQLite (Microsoft.Data.Sqlite) | Public domain | Local metadata |
| Manifests | JSON (System.Text.Json) | Built-in | Human-editable |
| Testing | xUnit | MIT | .NET standard |
| Plug-in model | MEF + AssemblyLoadContext | MIT/built-in | Adapter isolation |
| Binary diff/patch | DeltaSharp | MIT | .NET 10 compatible |
| PE read/write | AsmResolver or PeNet | MIT | PE file manipulation |
| Native hooking bridge | C++ + Detours/SlimDetours pattern | Detours: MS Research; SlimDetours: MIT | C++ only when necessary |
| App discovery | Registry + Win32 APIs | Built-in | No external dep |
| Backup | File snapshots + VSS | Built-in | Windows native |
| CI/CD | GitHub Actions | Free tier | £0 budget |

## Technologies evaluated and rejected/not selected

### Hooking libraries
- **Microsoft Detours** — C++, industry standard, but MS Research license (not OSI-approved) and C++ only. Selected pattern for the C++ bridge; not used directly in C#.
- **SlimDetours (KNSoft)** — improved Detours, MIT, used by ExplorerPatcher and Windhawk. Good candidate for the C++ bridge.
- **Reloaded.Hooks** — C# managed hooking, NuGet, x86/x64. Considered but less mature for remote-process injection; kept as fallback.
- **Harmony** — .NET IL hooking only; irrelevant for native Win32 app patching.
- **detours.net** — unmaintained (last commit 2018). Rejected.
- **NeoHook** — Rust; not preferred language.

### PE/binary libraries
- **AsmResolver** — C#, MIT, active (3500+ commits), reads/writes PE and .NET modules. Primary candidate.
- **PeNet** — C#, MIT, .NET 10 target, PE header parser. Secondary candidate.
- **DeltaSharp** — .NET binary diff/patch, MIT, .NET 10 compatible. Selected for patch creation/apply.
- **SNR Patch Engine** — C# search/replace with masks, MIT. Useful for pattern-based patches.
- **peforge** — C++17; rejected (C++ only when necessary).
- **HexSpell** — Rust; rejected.

### App discovery
- **Registry Uninstall keys** — Selected. Reliable, documented, matches Control Panel.
- **Win32_Product WMI** — Rejected: triggers MSI consistency checks, slow, admin required.
- **shell:AppsFolder** — UI-only, unreliable for automation.
- **WinGet** — Not all apps registered; supplementary only.

### Rollback
- **File snapshots (content-addressed)** — Selected. Reliable file-level restore.
- **Volume Shadow Copy (VSS)** — Selected as optional volume-level rollback. Windows XP+, COM APIs, `VSS_CTX_APP_ROLLBACK` context suitable.
- **System Restore** — Rejected: too coarse, system-level, not patch-granular.

### Plug-in model
- **MEF** — Selected. Composition-based, declarative, .NET built-in.
- **MAF/System.AddIn** — Rejected: heavy, legacy, .NET Framework.
- **Assembly.LoadFrom** — Rejected: no isolation/unload.
- **AssemblyLoadContext** — Selected alongside MEF for isolation.

### UI
- **WinUI 3** — Selected. Windows-native.
- **WPF** — Rejected: legacy.
- **Avalonia** — Rejected: not Windows-native-first.
- **MAUI** — Rejected: mobile-focused.

## Version rationale (.NET 10)
- DeltaSharp explicitly targets .NET 8/9/10/11 + netstandard2.0
- PeNet targets .NET 10
- WinUI 3 requires .NET with Windows App SDK
- Long-term support alignment

## Budget (£0)
- All selected libraries are MIT/permissive or built-in
- GitHub Actions free tier for CI
- No paid services, no paid AI models