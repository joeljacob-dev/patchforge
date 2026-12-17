using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PatchForge.App.Wpf.Services;

namespace PatchForge.App.Wpf.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
    private readonly IThemeService _themeService;

    [ObservableProperty]
    private string _repositoryPath = string.Empty;

    [ObservableProperty]
    private string _backupPath = string.Empty;

    [ObservableProperty]
    private bool _autoRefresh = false;

    [ObservableProperty]
    private string _theme = "Light";

    public SettingsViewModel(IThemeService themeService)
    {
        _themeService = themeService;
        Theme = _themeService.CurrentTheme;
    }

    [RelayCommand]
    private void ChangeTheme()
    {
        _themeService.SetTheme(Theme);
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        await Task.CompletedTask;
    }
}
