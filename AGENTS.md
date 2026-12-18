# AGENTS.md — PATCHFORGE

## Project Overview
Windows-native application modification ecosystem (WPF, .NET 10, C#)

## Build Commands
```bash
# Restore packages
dotnet restore PatchForge.slnx

# Build core library and tests
dotnet build src/PatchForge.Core/PatchForge.Core.csproj
dotnet build src/PatchForge.Tests/PatchForge.Tests.csproj

# Build WPF application (primary UI)
dotnet build src/PatchForge.App.Wpf/PatchForge.App.Wpf.csproj

# Build Avalonia PoC (alternative UI framework)
dotnet build src/PatchForge.App.Avalonia/PatchForge.App.Avalonia.csproj

# Run all tests
dotnet test src/PatchForge.Tests/PatchForge.Tests.csproj
```

## Project Structure
```
src/
├── PatchForge.Core/       # Class library - core services, models, data, packaging
├── PatchForge.App/        # WinUI 3 desktop app (BLOCKED: XamlCompiler issue)
├── PatchForge.App.Wpf/    # WPF desktop application (primary UI)
│   ├── Views/             # XAML views
│   ├── ViewModels/        # MVVM view models
│   ├── Services/          # Navigation, dialog, theme services
│   ├── Converters/        # Value converters
│   └── Themes/            # Light/dark theme resources
├── PatchForge.App.Avalonia/# Avalonia PoC (builds successfully)
└── PatchForge.Tests/      # xUnit test project (166 tests passing)
```

## Key Components (Core)
- **Services**: AppDiscoveryService, ManifestValidator, BackupManager, PatchHistoryStore, CompatibilityDetector, JsonConfigurationPatcher, PackageSigningService, PackageTrustService
- **Packaging**: ZipPackageReader, ZipPackageWriter, LocalPatchRepository, DependencyResolver, TransactionalPackageInstaller, PatchProfileManager, RemoteRepositoryService, IRemoteRepositoryClient
- **Data**: PatchForgeDbContext (SQLite), entities for apps, patches, history, backups, repos, packages, profiles, publisher trusts, remote repositories
- **Models**: PatchManifest, InstalledApp, PatchFile, PatchHook, PackageMetadata, PackageIndexEntity, PatchProfileEntity, PublisherTrust, RepositoryPackageInfo, RepositoryIndex, RemoteRepository
- **Adapters**: CustomizationAdapter, FunctionalityAdapter, BinaryAdapter, AdapterFactory

## WPF Components
- **Services**: INavigationService, IDialogService, IThemeService
- **ViewModels**: ViewModelBase, MainViewModel, DashboardViewModel, ApplicationsViewModel, RepositoryViewModel, PackageDetailsViewModel, InstallationWizardViewModel, ProfilesViewModel, HistoryViewModel, SettingsViewModel, RepositoryManagerViewModel
- **Views**: MainWindow, DashboardView, ApplicationsView, RepositoryView, PackageDetailsView, InstallationWizardView, ProfilesView, HistoryView, SettingsView, RepositoryManagerView

## Coding Conventions
- C# 13, .NET 10, nullable enabled, implicit usings
- Minimal comments (only for non-obvious logic)
- Records for immutable data models
- Interface-based services for testability
- Collection expressions where appropriate
- MVVM pattern with CommunityToolkit.Mvvm

## Test Coverage (166 tests)
- PackageFormatTests: 9 tests
- RepositoryTests: 11 tests
- DependencyResolverTests: 10 tests
- ProfileTests: 14 tests
- InstallationTests: 4 tests
- EndToEndIntegrationTests: 5 tests
- SignatureVerificationTests: 7 tests
- TrustModelTests: 7 tests
- MaliciousPackageTests: 7 tests
- AdversarialSecurityTests: 11 tests
- HttpRemoteRepositoryClientTests: 8 tests
- InstallerApplyRollbackTests: 24 tests
- BackupRollbackTests: 4 tests
- FunctionalityAdapterTests: 1 test
- Plus Phase 1 & 2 tests (42 tests)

## Known Issues
- **WinUI 3 App**: Build fails with XamlCompiler error (environmental issue). WPF is the primary UI.
- SQLitePCLRaw vulnerability warning (GHSA-2m69-gcr7-jv3q) - upstream, monitor for fix.

## Next Actions (Post-Phase 6)
1. Compile Inno Setup installer (requires Inno Setup 6 installation)
2. Generate SHA-256 hashes for installer
3. Submit WinGet manifest to microsoft/winget-pkgs
4. Create GitHub release with installer assets
5. Consider code signing certificate for production release