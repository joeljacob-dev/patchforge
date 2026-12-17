using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PatchForge.App.Wpf.Services;
using PatchForge.Core.Models;
using PatchForge.Core.Services;

namespace PatchForge.App.Wpf.ViewModels;

public partial class ApplicationsViewModel : ViewModelBase
{
    private readonly IAppDiscoveryService _appDiscovery;

    [ObservableProperty]
    private List<InstalledApp> _apps = new();

    [ObservableProperty]
    private InstalledApp? _selectedApp;

    [ObservableProperty]
    private string _searchText = string.Empty;

    public List<InstalledApp> FilteredApps =>
        string.IsNullOrWhiteSpace(SearchText)
            ? Apps
            : Apps.Where(a => a.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                              a.Publisher.Contains(SearchText, StringComparison.OrdinalIgnoreCase)).ToList();

    public ApplicationsViewModel(IAppDiscoveryService appDiscovery)
    {
        _appDiscovery = appDiscovery;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        ClearError();
        IsLoading = true;

        try
        {
            Apps = await _appDiscovery.GetInstalledAppsAsync();
            OnPropertyChanged(nameof(FilteredApps));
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
    private void Refresh() => _ = LoadAsync();

    partial void OnSearchTextChanged(string value) => OnPropertyChanged(nameof(FilteredApps));
}
