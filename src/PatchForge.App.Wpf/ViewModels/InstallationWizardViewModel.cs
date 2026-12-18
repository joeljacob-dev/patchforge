using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PatchForge.App.Wpf.Services;
using PatchForge.Core.Models;
using PatchForge.Core.Packaging;
using PatchForge.Core.Services;

namespace PatchForge.App.Wpf.ViewModels;

public enum InstallationStep
{
    SelectPackage,
    ValidatePackage,
    CheckCompatibility,
    ResolveDependencies,
    DetectConflicts,
    PresentPlan,
    UserApproval,
    BackupCreation,
    Installation,
    PostInstallVerification,
    HistoryRecording,
    Completed,
    Failed,
    RolledBack
}

public partial class InstallationWizardViewModel : ViewModelBase, INavigationAware
{
    private readonly IPatchRepository _repository;
    private readonly IDependencyResolver _dependencyResolver;
    private readonly IManifestValidator _manifestValidator;
    private readonly ICompatibilityDetector _compatibilityDetector;
    private readonly IPackageInstaller _installer;
    private readonly IAppDiscoveryService _appDiscovery;
    private readonly IDialogService _dialogService;
    private readonly INavigationService _navigation;

    [ObservableProperty]
    private InstallationStep _currentStep = InstallationStep.SelectPackage;

    [ObservableProperty]
    private PackageMetadata? _selectedPackage;

    [ObservableProperty]
    private PatchManifest? _manifest;

    [ObservableProperty]
    private List<InstalledApp> _apps = new();

    [ObservableProperty]
    private InstalledApp? _selectedApp;

    [ObservableProperty]
    private PackageValidationResult? _validationResult;

    [ObservableProperty]
    private CompatibilityResult? _compatibilityResult;

    [ObservableProperty]
    private DependencyResolutionResult? _dependencyResult;

    [ObservableProperty]
    private List<PackageConflict> _conflicts = new();

    [ObservableProperty]
    private string _installationPlan = string.Empty;

    [ObservableProperty]
    private PackageTrustResult? _trustResult;

    [ObservableProperty]
    private bool _userApproved;

    [ObservableProperty]
    private string[] _backedUpFiles = Array.Empty<string>();

    [ObservableProperty]
    private string[] _appliedFiles = Array.Empty<string>();

    [ObservableProperty]
    private string[] _failedFiles = Array.Empty<string>();

    public InstallationWizardViewModel(
        IPatchRepository repository,
        IDependencyResolver dependencyResolver,
        IManifestValidator manifestValidator,
        ICompatibilityDetector compatibilityDetector,
        IPackageInstaller installer,
        IAppDiscoveryService appDiscovery,
        IDialogService dialogService,
        INavigationService navigation)
    {
        _repository = repository;
        _dependencyResolver = dependencyResolver;
        _manifestValidator = manifestValidator;
        _compatibilityDetector = compatibilityDetector;
        _installer = installer;
        _appDiscovery = appDiscovery;
        _dialogService = dialogService;
        _navigation = navigation;
    }

    public void OnNavigatedTo(object? parameter)
    {
        if (parameter is string packageId)
        {
            _ = LoadPackageAsync(packageId);
        }
    }

    [RelayCommand]
    private async Task LoadPackageAsync(string packageId)
    {
        ClearError();
        IsLoading = true;

        try
        {
            SelectedPackage = await _repository.GetPackageMetadataAsync(packageId);
            Manifest = await _repository.GetPackageManifestAsync(packageId);
            Apps = await _appDiscovery.GetInstalledAppsAsync();

            if (Manifest != null)
            {
                var targetApp = Apps.FirstOrDefault(a =>
                    a.Id == Manifest.TargetAppId || a.Name == Manifest.TargetAppName);
                SelectedApp = targetApp;
            }

            CurrentStep = InstallationStep.SelectPackage;
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task ValidatePackageAsync()
    {
        if (SelectedPackage == null) return;

        ClearError();
        IsLoading = true;
        StatusMessage = "Validating package...";

        try
        {
            ValidationResult = await _repository.VerifyPackageAsync(SelectedPackage.PackageId);

            if (ValidationResult.IsValid)
            {
                CurrentStep = InstallationStep.CheckCompatibility;
            }
            else
            {
                SetError($"Package validation failed: {string.Join("; ", ValidationResult.Errors)}");
            }
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
        finally
        {
            IsLoading = false;
            StatusMessage = null;
        }
    }

    [RelayCommand]
    private async Task CheckCompatibilityAsync()
    {
        if (Manifest == null || SelectedApp == null) return;

        ClearError();
        IsLoading = true;
        StatusMessage = "Checking compatibility...";

        try
        {
            CompatibilityResult = await _compatibilityDetector.CheckCompatibilityAsync(SelectedApp, Manifest);

            if (CompatibilityResult.Status != CompatibilityStatus.Incompatible)
            {
                CurrentStep = InstallationStep.ResolveDependencies;
            }
            else
            {
                SetError($"Incompatible: {CompatibilityResult.Reason}");
            }
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
        finally
        {
            IsLoading = false;
            StatusMessage = null;
        }
    }

    [RelayCommand]
    private async Task ResolveDependenciesAsync()
    {
        if (SelectedPackage == null) return;

        ClearError();
        IsLoading = true;
        StatusMessage = "Resolving dependencies...";

        try
        {
            DependencyResult = await _dependencyResolver.ResolveDependenciesAsync(
                SelectedPackage.PackageId, _repository);

            if (DependencyResult.Status == DependencyResolutionStatus.Resolved)
            {
                CurrentStep = InstallationStep.DetectConflicts;
            }
            else if (DependencyResult.Status == DependencyResolutionStatus.MissingDependency)
            {
                SetError($"Missing dependencies: {string.Join(", ", DependencyResult.MissingDependencies)}");
            }
            else if (DependencyResult.Status == DependencyResolutionStatus.CircularDependency)
            {
                SetError($"Circular dependency: {string.Join(" -> ", DependencyResult.CircularDependencyChain)}");
            }
            else
            {
                SetError($"Dependency resolution failed: {DependencyResult.Status}");
            }
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
        finally
        {
            IsLoading = false;
            StatusMessage = null;
        }
    }

    [RelayCommand]
    private async Task DetectConflictsAsync()
    {
        if (SelectedPackage == null || DependencyResult == null) return;

        ClearError();
        IsLoading = true;
        StatusMessage = "Checking conflicts...";

        try
        {
            var allPackages = DependencyResult.ResolvedOrder;
            var conflictCheck = await _dependencyResolver.CheckConflictsAsync(allPackages, _repository);
            Conflicts = conflictCheck.Conflicts;

            if (conflictCheck.Conflicts.Count == 0)
            {
                CurrentStep = InstallationStep.PresentPlan;
            }
            else
            {
                SetError($"Conflicts detected: {string.Join("; ", conflictCheck.Conflicts.Select(c => $"{c.PackageId1} <-> {c.PackageId2}"))}");
            }
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
        }
        finally
        {
            IsLoading = false;
            StatusMessage = null;
        }
    }

    [RelayCommand]
    private async Task PresentPlanAsync()
    {
        if (Manifest == null || SelectedApp == null || SelectedPackage == null) return;

        try
        {
            TrustResult = await _installer.EvaluateTrustAsync(SelectedPackage.PackageId);
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
            return;
        }

        var plan = new System.Text.StringBuilder();
        plan.AppendLine($"Package: {Manifest.Name} v{Manifest.Version}");
        plan.AppendLine($"Target: {SelectedApp.Name} v{SelectedApp.Version}");
        plan.AppendLine($"Category: {Manifest.Category}");
        plan.AppendLine($"Trust: {TrustResult.TrustLevel}. {TrustResult.Reason}");
        if (TrustResult.IsSigned && !string.IsNullOrEmpty(TrustResult.SignatureError))
            plan.AppendLine("This package will not be installed: its signature does not match its contents.");
        plan.AppendLine();

        if (Manifest.Files != null && Manifest.Files.Length > 0)
        {
            plan.AppendLine("Files to modify:");
            foreach (var file in Manifest.Files)
            {
                plan.AppendLine($"  - {file.RelativePath} ({file.Operation})");
            }
        }

        if (Manifest.Hooks != null && Manifest.Hooks.Length > 0)
        {
            plan.AppendLine("Hooks:");
            foreach (var hook in Manifest.Hooks)
            {
                plan.AppendLine($"  - {hook.TargetModule}!{hook.TargetFunction}");
            }
        }

        if (DependencyResult?.ResolvedOrder != null)
        {
            plan.AppendLine();
            plan.AppendLine("Dependencies:");
            foreach (var dep in DependencyResult.ResolvedOrder)
            {
                plan.AppendLine($"  - {dep}");
            }
        }

        InstallationPlan = plan.ToString();
        CurrentStep = InstallationStep.UserApproval;
    }

    [RelayCommand]
    private async Task ApproveInstallationAsync()
    {
        if (!UserApproved) return;

        if (SelectedPackage == null || SelectedApp == null) return;

        ClearError();
        IsLoading = true;
        CurrentStep = InstallationStep.Installation;
        StatusMessage = "Backing up and applying files...";

        try
        {
            // The user has seen the plan, including its trust verdict, and confirmed it.
            var result = await _installer.InstallPackageAsync(
                SelectedPackage.PackageId,
                SelectedApp.Id,
                userPreApproved: true);

            BackedUpFiles = result.BackedUpFiles;
            AppliedFiles = result.AppliedFiles;
            FailedFiles = result.FailedFiles;

            if (result.Success)
            {
                CurrentStep = InstallationStep.Completed;
            }
            else
            {
                SetError($"Installation failed: {result.ErrorMessage}");
                CurrentStep = InstallationStep.Failed;
            }
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
            CurrentStep = InstallationStep.Failed;
        }
        finally
        {
            IsLoading = false;
            StatusMessage = null;
        }
    }

    [RelayCommand]
    private void Rollback()
    {
        _navigation.NavigateTo<DashboardViewModel>();
    }

    partial void OnUserApprovedChanged(bool value)
    {
        if (value && SelectedPackage != null && Manifest != null && SelectedApp != null)
        {
            var plan = new System.Text.StringBuilder();
            plan.AppendLine($"Install '{Manifest.Name} v{Manifest.Version}' to '{SelectedApp.Name}'?");
            plan.AppendLine();
            plan.AppendLine("This will modify application files. A backup will be created first.");
            plan.AppendLine("You can rollback at any time from the History screen.");

            if (_dialogService.ShowConfirmation(plan.ToString(), "Confirm Installation"))
            {
                UserApproved = true;
            }
            else
            {
                UserApproved = false;
            }
        }
    }
}
