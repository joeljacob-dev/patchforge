using System.Windows;
using System.Windows.Controls;
using PatchForge.App.Wpf.Services;
using PatchForge.App.Wpf.ViewModels;

namespace PatchForge.App.Wpf;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly INavigationService _navigation;
    private readonly IThemeService _themeService;

    public MainWindow(MainViewModel viewModel, INavigationService navigation, IThemeService themeService)
    {
        _viewModel = viewModel;
        _navigation = navigation;
        _themeService = themeService;
        InitializeComponent();
        DataContext = _viewModel;

        NavigationList.SelectionChanged += NavigationList_SelectionChanged;
    }

    private void NavigationList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (NavigationList.SelectedItem is ListBoxItem item)
        {
            var tag = item.Tag?.ToString();
            switch (tag)
            {
                case "Dashboard":
                    _navigation.NavigateTo<DashboardViewModel>();
                    break;
                case "Applications":
                    _navigation.NavigateTo<ApplicationsViewModel>();
                    break;
                case "Repository":
                    _navigation.NavigateTo<RepositoryViewModel>();
                    break;
                case "Profiles":
                    _navigation.NavigateTo<ProfilesViewModel>();
                    break;
                case "History":
                    _navigation.NavigateTo<HistoryViewModel>();
                    break;
                case "RepoManager":
                    _navigation.NavigateTo<RepositoryManagerViewModel>();
                    break;
            }
        }
    }

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        _themeService.ToggleTheme();
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        _navigation.NavigateTo<SettingsViewModel>();
    }
}
