using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PatchForge.App.Wpf.Services;
using PatchForge.Core.Models;
using PatchForge.Core.Packaging;
using PatchForge.Core.Services;

namespace PatchForge.App.Wpf.ViewModels;

public partial class PackageDetailsViewModel : ViewModelBase, INavigationAware
{
    private readonly IPatchRepository _repository;
    private readonly IDialogService _dialogService;

    [ObservableProperty]
    private PackageMetadata? _metadata;

    [ObservableProperty]
    private PatchManifest? _manifest;

    [ObservableProperty]
    private List<PackageEntry> _payloadFiles = new();

    [ObservableProperty]
    private PackageValidationResult? _validation;

    public PackageDetailsViewModel(
        IPatchRepository repository,
        IDialogService dialogService)
    {
        _repository = repository;
        _dialogService = dialogService;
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
            Metadata = await _repository.GetPackageMetadataAsync(packageId);
            Manifest = await _repository.GetPackageManifestAsync(packageId);
            PayloadFiles = await _repository.ListPackageFilesAsync(packageId);
            Validation = await _repository.VerifyPackageAsync(packageId);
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
    private async Task InstallPackage()
    {
        if (Manifest == null || Metadata == null) return;

        _dialogService.ShowMessage(
            $"Installation wizard for '{Metadata.Name}' will open.", "Installation");
        // Navigation to InstallationWizard handled by the calling view
    }
}
