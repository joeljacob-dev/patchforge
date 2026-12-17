using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PatchForge.App.Wpf.Services;

namespace PatchForge.App.Wpf.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly INavigationService _navigation;

    [ObservableProperty]
    private object? _currentView;

    public MainViewModel(INavigationService navigation)
    {
        _navigation = navigation;
        _navigation.Navigated += (_, _) => CurrentView = _navigation.CurrentView;
        _navigation.NavigateTo<DashboardViewModel>();
    }

    [RelayCommand]
    private void NavigateDashboard() => _navigation.NavigateTo<DashboardViewModel>();

    [RelayCommand]
    private void NavigateApplications() => _navigation.NavigateTo<ApplicationsViewModel>();

    [RelayCommand]
    private void NavigateRepository() => _navigation.NavigateTo<RepositoryViewModel>();

    [RelayCommand]
    private void NavigateProfiles() => _navigation.NavigateTo<ProfilesViewModel>();

    [RelayCommand]
    private void NavigateHistory() => _navigation.NavigateTo<HistoryViewModel>();

    [RelayCommand]
    private void NavigateSettings() => _navigation.NavigateTo<SettingsViewModel>();
}
