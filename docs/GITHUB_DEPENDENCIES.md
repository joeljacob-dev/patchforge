# GITHUB DEPENDENCIES — PATCHFORGE

Reusable open-source GitHub implementations studied during research. All licenses verified as permissive (MIT or built-in .NET) except reference-only GPL projects.

## Primary dependencies (MIT/permissive — intended for use)

| Library | Repo | License | Purpose | .NET 10 support |
|---------|------|---------|---------|-----------------|
| DeltaSharp | github.com/israellot/DeltaSharp | MIT | Binary diff & patch creation/apply | Yes (.NET 8-11) |
| AsmResolver | github.com/Washi1337/AsmResolver | MIT | PE file read/write/modify | Yes (multi-target) |
| PeNet | github.com/secana/PeNet | MIT | PE header parsing | Yes (.NET 10) |
| KNSoft.SlimDetours | github.com/KNSoft/KNSoft.SlimDetours | MIT | C++ hooking bridge (Detours-based) | C++ native |
| Microsoft Detours | github.com/microsoft/Detours | MS Research | Reference for C++ hooking bridge | C++ native |

## Reference architectures (GPL-3.0 — study only, NO code reuse)

| Project | Repo | License | What it informs |
|---------|------|---------|-----------------|
| Windhawk | github.com/ramensoftware/windhawk | GPL-3.0 | Marketplace UI, global injection/hooking, source-transparency, mod-as-single-file |
| Windhawk ARCHITECTURE.md | github.com/ramensoftware/windhawk/main/ARCHITECTURE.md | GPL-3.0 | High-level architecture, Rust core + React UI split |
| Morphe patches | github.com/MorpheApp/morphe-patches | GPL-3.0 | Patch bundles, compatibility declarations, patch dependencies |
| Morphe patcher | github.com/MorpheApp/morphe-patcher | GPL-3.0 | Patch execution model, fingerprints, extendWith |
| Morphe manager | github.com/MorpheApp/morphe-manager | GPL-3.0 | Simple/expert modes, patch sources, update marks, batch patching |

## Other mod managers studied (reference only)

| Project | Repo | License | Notes |
|---------|------|---------|-------|
| Modrex | github.com/modrexio/modrex | MIT | Game mod manager, load order, health check |
| Modrix | github.com/ParkerrDev/Modrix | MIT | Cross-platform, backup originals, conflict detection |
| UE Mod Manager | github.com/KintaroModding/uemodmanager | GPL-3.0 | .NET 8, SHA-256 per-file checksums |
| G3M | github.com/y114git/G3M | GPL-3.0 | Python, patches, profiles, restore points |
| universal-game-mod-manager | github.com/Indigo-0167/universal-game-mod-manager | (open) | Game discovery across Steam/GOG/Epic/itch |

## NuGet packages (built-in or MIT)

| Package | Purpose |
|---------|---------|
| Microsoft.Data.Sqlite | SQLite access |
| Microsoft.WindowsAppSDK / Microsoft.Windows.WinUI | WinUI 3 |
| System.ComponentModel.Composition | MEF |
| System.Text.Json | JSON manifests |
| xUnit | Testing |

## Verification steps before adding any dependency
1. Inspect source code (done above for primary candidates)
2. Review license (MIT/permissive confirmed; GPL = reference only)
3. Check executable scripts/hooks — none for NuGet packages
4. Check permissions — NuGet packages are libraries, no install scripts
5. Evaluate security — AsmResolver and PeNet parse untrusted PE files; sandbox parsing, validate bounds
6. Check duplication — avoid overlapping PE libraries (pick AsmResolver OR PeNet)
7. Estimate token overhead — all are NuGet packages, no local build overhead

## Duplication check
- AsmResolver vs PeNet: both parse PE. Select one primary (AsmResolver has more features: read/modify/write; PeNet is parser-focused). Recommend AsmResolver primary, PeNet as fallback.
- DeltaSharp vs SNR Patch Engine: DeltaSharp for binary diff/patch; SNR for pattern search/replace. Complementary, not overlapping.
