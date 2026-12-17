using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PatchForge.App.Wpf.Services;
using PatchForge.Core.Models;
using PatchForge.Core.Packaging;
using PatchForge.Core.Services;

namespace PatchForge.App.Wpf.ViewModels;

public partial class RepositoryViewModel : ViewModelBase
{
    private readonly IPatchRepository _repository;
    private readonly IPackageReader _packageReader;
    private readonly IDialogService _dialogService;
    private readonly INavigationService _navigation;

    [ObservableProperty]
    private List<PackageMetadata> _packages = new();

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private PackageMetadata? _selectedPackage;

    public List<PackageMetadata> FilteredPackages =>
        string.IsNullOrWhiteSpace(SearchText)
            ? Packages
            : Packages.Where(p => p.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                                  p.PackageId.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                                  p.Author.Contains(SearchText, StringComparison.OrdinalIgnoreCase)).ToList();

    public RepositoryViewModel(
        IPatchRepository repository,
        IPackageReader packageReader,
        IDialogService dialogService,
        INavigationService navigation)
    {
        _repository = repository;
        _packageReader = packageReader;
        _dialogService = dialogService;
        _navigation = navigation;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        ClearError();
        IsLoading = true;

        try
        {
            Packages = await _repository.ListPackagesAsync();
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
    private async Task ImportPackage()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select Patch Package",
            Filter = "PATCHFORGE Package (*.pfpkg)|*.pfpkg"
        };

        if (dialog.ShowDialog() == true)
        {
            ClearError();
            IsLoading = true;
            StatusMessage = "Importing package...";

            try
            {
                var result = await _repository.ImportPackageAsync(dialog.FileName);
                if (result.Success)
                {
                    await LoadAsync();
                    StatusMessage = $"Package '{result.PackageId}' imported successfully.";
                }
                else
                {
                    SetError($"Import failed: {string.Join("; ", result.Errors)}");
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
    }

    [RelayCommand]
    private async Task ValidatePackage()
    {
        if (SelectedPackage == null) return;

        ClearError();
        IsLoading = true;

        try
        {
            var validation = await _repository.VerifyPackageAsync(SelectedPackage.PackageId);
            if (validation.IsValid)
            {
                _dialogService.ShowMessage($"Package '{SelectedPackage.Name}' is valid.", "Validation Result");
            }
            else
            {
                _dialogService.ShowMessage($"Package is invalid:{System.Environment.NewLine}{string.Join(System.Environment.NewLine, validation.Errors)}", "Validation Result");
            }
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
    private void ViewPackageDetails()
    {
        if (SelectedPackage != null)
        {
            _navigation.NavigateTo<PackageDetailsViewModel>(SelectedPackage.PackageId);
        }
    }

    [RelayCommand]
    private async Task RemovePackage()
    {
        if (SelectedPackage == null) return;

        if (!_dialogService.ShowConfirmation(
            $"Are you sure you want to remove '{SelectedPackage.Name}' from the repository?",
            "Remove Package"))
        {
            return;
        }

        ClearError();
        IsLoading = true;

        try
        {
            var result = await _repository.RemovePackageAsync(SelectedPackage.PackageId);
            if (result.Success)
            {
                await LoadAsync();
            }
            else
            {
                SetError($"Remove failed: {string.Join("; ", result.Errors)}");
            }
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

    partial void OnSearchTextChanged(string value) => OnPropertyChanged(nameof(FilteredPackages));
}
