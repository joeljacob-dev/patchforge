using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PatchForge.Core.Models;
using PatchForge.Core.Services;

namespace PatchForge.App;

public sealed partial class AppsPage : Page
{
    private readonly AppDiscoveryService _appDiscovery;

    public AppsPage()
    {
        _appDiscovery = App.Services.GetRequiredService<AppDiscoveryService>();
        this.InitializeComponent();
        Loaded += AppsPage_Loaded;
    }

    private async void AppsPage_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadAppsAsync();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        await LoadAppsAsync();
    }

    private async System.Threading.Tasks.Task LoadAppsAsync()
    {
        var apps = await _appDiscovery.GetInstalledAppsAsync();
        AppsListView.ItemsSource = apps;
    }
}