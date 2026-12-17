using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using PatchForge.Core.Services;

namespace PatchForge.App.Avalonia;

public partial class MainWindow : Window
{
    private readonly IAppDiscoveryService _appDiscovery;

    public MainWindow()
    {
        _appDiscovery = App.Services.GetRequiredService<IAppDiscoveryService>();
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private async void Apps_Click(object? sender, RoutedEventArgs e)
    {
        var apps = await _appDiscovery.GetInstalledAppsAsync();
        var listBox = new ListBox();
        foreach (var app in apps)
        {
            listBox.Items.Add($"{app.Name} v{app.Version} - {app.Publisher}");
        }
        this.FindControl<ContentControl>("ContentControl").Content = listBox;
    }

    private void Patches_Click(object? sender, RoutedEventArgs e)
    {
        this.FindControl<ContentControl>("ContentControl").Content = new TextBlock { Text = "Patches page (PoC)", FontSize = 24 };
    }

    private void History_Click(object? sender, RoutedEventArgs e)
    {
        this.FindControl<ContentControl>("ContentControl").Content = new TextBlock { Text = "History page (PoC)", FontSize = 24 };
    }

    private void Settings_Click(object? sender, RoutedEventArgs e)
    {
        this.FindControl<ContentControl>("ContentControl").Content = new TextBlock { Text = "Settings page (PoC)", FontSize = 24 };
    }
}