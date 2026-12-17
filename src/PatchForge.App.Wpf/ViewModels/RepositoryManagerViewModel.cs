using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using PatchForge.App.Wpf.Services;
using PatchForge.Core.Models;
using PatchForge.Core.Packaging;
using PatchForge.Core.Services;

namespace PatchForge.App.Wpf.ViewModels;

public partial class RepositoryManagerViewModel : ViewModelBase, INavigationAware
{
    private readonly IRemoteRepositoryService _remoteRepositoryService;
    private readonly IDialogService _dialogService;

    [ObservableProperty]
    private List<RemoteRepository> _repositories = new();

    [ObservableProperty]
    private RemoteRepository? _selectedRepository;

    [ObservableProperty]
    private string _newRepositoryName = string.Empty;

    [ObservableProperty]
    private string _newRepositoryUrl = string.Empty;

    [ObservableProperty]
    private string _newRepositoryType = "GitHub";

    [ObservableProperty]
    private string _newRepositoryTrustLevel = "Unknown";

    public RepositoryManagerViewModel(
        IRemoteRepositoryService remoteRepositoryService,
        IDialogService dialogService)
    {
        _remoteRepositoryService = remoteRepositoryService;
        _dialogService = dialogService;
    }

    public void OnNavigatedTo(object? parameter)
    {
        _ = LoadAsync();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        ClearError();
        IsLoading = true;

        try
        {
            Repositories = await _remoteRepositoryService.ListRepositoriesAsync();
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
    private async Task AddRepository()
    {
        if (string.IsNullOrWhiteSpace(NewRepositoryName) ||
            string.IsNullOrWhiteSpace(NewRepositoryUrl))
        {
            SetError("Repository name and URL are required.");
            return;
        }

        ClearError();
        IsLoading = true;

        try
        {
            var type = Enum.Parse<RepositoryType>(NewRepositoryType);
            var trustLevel = Enum.Parse<RepositoryTrustLevel>(NewRepositoryTrustLevel);

            await _remoteRepositoryService.AddRepositoryAsync(
                NewRepositoryName, NewRepositoryUrl, type, trustLevel);

            NewRepositoryName = string.Empty;
            NewRepositoryUrl = string.Empty;
            NewRepositoryType = "GitHub";
            NewRepositoryTrustLevel = "Unknown";

            await LoadAsync();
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
    private async Task RemoveRepository()
    {
        if (SelectedRepository == null) return;

        if (!_dialogService.ShowConfirmation(
            $"Are you sure you want to remove repository '{SelectedRepository.Name}'?",
            "Remove Repository"))
        {
            return;
        }

        ClearError();
        IsLoading = true;

        try
        {
            await _remoteRepositoryService.RemoveRepositoryAsync(SelectedRepository.Id);
            await LoadAsync();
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
    private async Task RefreshRepository()
    {
        if (SelectedRepository == null) return;

        ClearError();
        IsLoading = true;

        try
        {
            var result = await _remoteRepositoryService.RefreshRepositoryAsync(SelectedRepository.Id);

            var message = $"Refreshed repository '{SelectedRepository.Name}':\n" +
                         $"- Scanned: {result.PackagesScanned}\n" +
                         $"- Added: {result.PackagesAdded}\n" +
                         $"- Updated: {result.PackagesUpdated}\n" +
                         $"- Removed: {result.PackagesRemoved}";

            if (result.Errors.Length > 0)
            {
                message += $"\n\nErrors:\n{string.Join("\n", result.Errors)}";
            }

            _dialogService.ShowMessage(message, "Repository Refresh");
            await LoadAsync();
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
    private async Task SetTrustLevel()
    {
        if (SelectedRepository == null) return;

        var trustLevels = new[] { "Unknown", "Trusted", "Untrusted", "Revoked" };
        var selected = _dialogService.ShowInput(
            $"Select trust level for '{SelectedRepository.Name}':\n" +
            string.Join("\n", trustLevels.Select((t, i) => $"{i + 1}. {t}")),
            "Set Trust Level",
            SelectedRepository.TrustLevel.ToString());

        if (selected == null) return;

        if (int.TryParse(selected, out var index) && index >= 1 && index <= trustLevels.Length)
        {
            var trustLevel = Enum.Parse<RepositoryTrustLevel>(trustLevels[index - 1]);

            ClearError();
            IsLoading = true;

            try
            {
                await _remoteRepositoryService.SetRepositoryTrustAsync(SelectedRepository.Id, trustLevel);
                await LoadAsync();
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
    }

    [RelayCommand]
    private async Task DiscoverPackages()
    {
        ClearError();
        IsLoading = true;
        StatusMessage = "Discovering packages from community repositories...";

        try
        {
            var packages = await _remoteRepositoryService.DiscoverPackagesAsync();

            var message = $"Discovered {packages.Count} packages from community repositories:\n\n" +
                         string.Join("\n", packages.Take(20).Select(p => $"- {p.Name} v{p.Version} ({p.Author})"));

            if (packages.Count > 20)
                message += $"\n... and {packages.Count - 20} more";

            _dialogService.ShowMessage(message, "Community Packages");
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

    public string RepositoryTypeDisplay => SelectedRepository?.Type.ToString() ?? string.Empty;
    public string TrustLevelDisplay => SelectedRepository?.TrustLevel.ToString() ?? string.Empty;

    partial void OnSelectedRepositoryChanged(RemoteRepository? value)
    {
        OnPropertyChanged(nameof(RepositoryTypeDisplay));
        OnPropertyChanged(nameof(TrustLevelDisplay));
    }
}
