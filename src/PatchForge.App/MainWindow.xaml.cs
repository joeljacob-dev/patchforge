using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PatchForge.Core.Services;
using PatchForge.Core.Models;

namespace PatchForge.App;

public sealed partial class MainWindow : Window
{
    private readonly AppDiscoveryService _appDiscovery;
    private readonly ManifestValidator _manifestValidator;
    private readonly BackupManager _backupManager;
    private readonly PatchHistoryStore _historyStore;
    private readonly CompatibilityDetector _compatibilityDetector;
    private readonly PatchEngine _patchEngine;

    public MainWindow(
        AppDiscoveryService appDiscovery,
        ManifestValidator manifestValidator,
        BackupManager backupManager,
        PatchHistoryStore historyStore,
        CompatibilityDetector compatibilityDetector,
        PatchEngine patchEngine)
    {
        _appDiscovery = appDiscovery;
        _manifestValidator = manifestValidator;
        _backupManager = backupManager;
        _historyStore = historyStore;
        _compatibilityDetector = compatibilityDetector;
        _patchEngine = patchEngine;

        this.InitializeComponent();
        this.Closed += MainWindow_Closed;
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        // Cleanup
    }

    private void NavView_BackRequested(NavigationView sender, NavigationViewBackRequestedEventArgs args)
    {
        if (ContentFrame.CanGoBack)
        {
            ContentFrame.GoBack();
        }
    }

    private void NavView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer is NavigationViewItem item)
        {
            var tag = item.Tag?.ToString();
            NavigateToPage(tag);
        }
    }

    private void NavigateToPage(string? tag)
    {
        switch (tag)
        {
            case "apps":
                ContentFrame.Navigate(typeof(AppsPage));
                break;
            case "patches":
                ContentFrame.Navigate(typeof(PatchesPage));
                break;
            case "history":
                ContentFrame.Navigate(typeof(HistoryPage));
                break;
            case "settings":
                ContentFrame.Navigate(typeof(SettingsPage));
                break;
        }
    }
}