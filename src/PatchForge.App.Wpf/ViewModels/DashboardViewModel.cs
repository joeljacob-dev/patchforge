using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PatchForge.App.Wpf.Services;
using PatchForge.Core.Models;
using PatchForge.Core.Packaging;
using PatchForge.Core.Services;

namespace PatchForge.App.Wpf.ViewModels;

public partial class DashboardViewModel : ViewModelBase
{
    private readonly IAppDiscoveryService _appDiscovery;
    private readonly IPatchRepository _repository;
    private readonly IPatchProfileManager _profileManager;
    private readonly IPatchHistoryStore _historyStore;

    [ObservableProperty]
    private List<InstalledApp> _installedApps = new();

    [ObservableProperty]
    private List<PackageMetadata> _repositoryPackages = new();

    [ObservableProperty]
    private List<PatchHistoryEntry> _recentHistory = new();

    [ObservableProperty]
    private PatchProfile? _activeProfile;

    [ObservableProperty]
    private int _appCount;

    [ObservableProperty]
    private int _patchCount;

    [ObservableProperty]
    private int _installedPatchCount;

    public DashboardViewModel(
        IAppDiscoveryService appDiscovery,
        IPatchRepository repository,
        IPatchProfileManager profileManager,
        IPatchHistoryStore historyStore)
    {
        _appDiscovery = appDiscovery;
        _repository = repository;
        _profileManager = profileManager;
        _historyStore = historyStore;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        ClearError();
        IsLoading = true;

        try
        {
            var apps = await _appDiscovery.GetInstalledAppsAsync();
            InstalledApps = apps;
            AppCount = apps.Count;

            var packages = await _repository.ListPackagesAsync();
            RepositoryPackages = packages;
            PatchCount = packages.Count;

            var history = await _historyStore.GetAllHistoryAsync(10);
            RecentHistory = history;
            InstalledPatchCount = history.Count(h => h.Success);

            var profiles = await _profileManager.ListProfilesAsync();
            ActiveProfile = profiles.FirstOrDefault(p => p.Type == ProfileType.Default);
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
