# UI FRAMEWORK INVESTIGATION — PATCHFORGE

## Executive Summary

| Criterion | WinUI 3 | WPF | Avalonia |
|-----------|---------|-----|----------|
| Build reliability | ❌ Blocked (XamlCompiler) | ✅ Builds | ✅ Builds |
| Windows native | ✅ First-class | ✅ Mature | ⚠ Cross-platform |
| .NET 10 support | ⚠ Preview issues | ✅ Stable | ✅ Stable |
| XAML compiler | ❌ Failing | ✅ Working | ✅ Working |
| Design system | Fluent UI | Classic WPF | Fluent (via themes) |
| Community | Growing | Large, mature | Growing |
| Long-term viability | Microsoft strategic | Maintenance mode | Community-driven |
| Recommendation | Blocked | ✅ Viable alternative | ✅ Viable alternative |

## WinUI 3 — Current State (BLOCKED)

### Build Error

The XamlCompiler.exe (.NET Framework 4.7.2 tool) exits with code 1 and produces no error output when compiling XAML for WinUI 3 projects.

### Combinations Tested

| Windows App SDK | .NET SDK | Result |
|-----------------|----------|--------|
| 1.3.230331000 | .NET 6 | ✗ Exit code 1 |
| 1.3.230331000 | .NET 8 | ✗ Exit code 1 |
| 1.4.230822000 | .NET 8 | ✗ Exit code 1 |
| 1.5.241001000 | .NET 8 | ✗ Exit code 1 |
| 1.6.250108002 | .NET 8 | ✗ Exit code 1 |
| 1.6.250108002 | .NET 9 | ✗ Exit code 1 |
| 1.6.250108002 | .NET 10 | ✗ Exit code 1 |

### Workarounds Attempted

- `DisableXbfGeneration=true` — Ignored by Windows App SDK targets
- `UseXamlCompilerExecutable=false` — Falls back to in-process CompileXaml task, fails with .NET version mismatch
- Stable vs preview SDK versions — All fail identically
- Minimal test project — Same failure

### Root Cause

Environmental issue with XamlCompiler in this development environment. The tool works with minimal JSON input but fails with project input (203+ reference assemblies). Suspected .NET Framework 4.7.2 host assembly loading conflict.

## WPF — Viable Alternative

### Build Result

✅ Builds successfully with .NET 10, Windows 10 SDK 10.0.19041.0

### Project Configuration

```xml
<TargetFramework>net10.0-windows10.0.19041.0</TargetFramework>
<UseWPF>true</UseWPF>
```

### Strengths

- Mature, stable framework (since .NET Framework 3.0)
- Excellent Visual Studio designer support
- Large community and extensive documentation
- No XAML compiler issues
- Full Windows API access
- Mature MVVM pattern support (CommunityToolkit.Mvvm already used in Core)

### Weaknesses

- Windows-only (no cross-platform)
- Legacy look and feel by default (requires styling for modern UI)
- Microsoft in maintenance mode (no new features)
- Larger runtime footprint than WinUI 3

### Verdict

**Viable replacement for WinUI 3.** Builds reliably, mature ecosystem, full Windows integration.

## Avalonia — Viable Alternative

### Build Result

✅ Builds successfully with .NET 10, Windows 10 SDK 10.0.19041.0

### Project Configuration

```xml
<TargetFramework>net10.0-windows10.0.19041.0</TargetFramework>
<PackageReference Include="Avalonia" Version="11.2.0" />
<PackageReference Include="Avalonia.Desktop" Version="11.2.0" />
```

### Strengths

- Cross-platform (Windows, macOS, Linux)
- Modern XAML dialect similar to WPF/UWP
- Active community development
- Fluent theme available for Windows-native look
- No XAML compiler issues
- Good MVVM support (Avalonia.ReactiveUI)

### Weaknesses

- Smaller community than WPF
- Less Visual Studio designer integration
- Cross-platform focus means some Windows-specific features may be limited
- Newer framework (less battle-tested for enterprise desktop apps)

### Verdict

**Viable replacement for WinUI 3.** Cross-platform bonus if future expansion needed, modern XAML, active development.

## Recommendation

### Short-term (Phase 3)

**Use WPF** for the PatchForge.App shell because:

1. ✅ Builds reliably in current environment
2. ✅ Mature, well-understood framework
3. ✅ Full Windows integration (Win32, registry, system APIs)
4. ✅ CommunityToolkit.Mvvm already integrated in Core
5. ✅ Large developer pool familiar with WPF
6. ✅ No XAML compiler issues

### Long-term (Post-Phase 3)

Re-evaluate WinUI 3 when:
- XamlCompiler issue is resolved (SDK update or environment fix)
- .NET 10 stabilizes for Windows App SDK development

### Migration Path

Core library is UI-framework independent. All services, models, data, and adapters are in PatchForge.Core with no UI dependencies. Migration from WinUI 3 to WPF (or Avalonia) requires only replacing the App project.

## Architecture Impact

No changes needed to PatchForge.Core. All services are registered via `IServiceCollection` and injected via constructors. The UI project simply resolves services and creates views.

```
PatchForge.Core (UI-independent)
├── Services (DI-registered)
├── Models
├── Data (SQLite)
├── Packaging (repo, dependency, installer, profiles)
└── Adapters

PatchForge.App (UI-specific)
├── WPF views (recommended)
├── Avalonia views (alternative)
└── WinUI 3 views (blocked, future)
```

## Next Steps

1. Migrate PatchForge.App from WinUI 3 to WPF
2. Implement WPF views for: app library, patch marketplace, patch selection, history, settings
3. Wire up DI container in WPF App.xaml.cs
4. Test end-to-end patch workflow
5. Document decision in DECISIONS.md
