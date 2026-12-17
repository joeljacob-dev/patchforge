using System.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PatchForge.Core.Adapters;
using PatchForge.Core.Data;
using PatchForge.Core.Models;
using PatchForge.Core.Packaging;
using PatchForge.Core.Services;
using Microsoft.EntityFrameworkCore;
using PatchForge.App.Wpf.Services;
using PatchForge.App.Wpf.ViewModels;
using PatchForge.App.Wpf.Views;

namespace PatchForge.App.Wpf;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;
    public static IConfiguration Configuration { get; private set; } = null!;
    public static ILoggerFactory LoggerFactory { get; private set; } = null!;

    public App()
    {
        var services = new ServiceCollection();
        ConfigureConfiguration();
        ConfigureServices(services);
        Services = services.BuildServiceProvider();
        LoggerFactory = Services.GetRequiredService<ILoggerFactory>();
    }

    private static void ConfigureConfiguration()
    {
        Configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .Build();
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddLogging(builder =>
        {
            builder.AddConfiguration(Configuration.GetSection("Logging"));
            builder.AddConsole();
        });

        services.AddDbContext<PatchForgeDbContext>(options =>
            options.UseSqlite("Data Source=patchforge.db"));

        services.AddSingleton<IConfiguration>(Configuration);

        services.AddSingleton<IAppDiscoveryService, AppDiscoveryService>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IThemeService, ThemeService>();

        services.AddSingleton<IPatchRepository, LocalPatchRepository>();
        services.AddSingleton<IDependencyResolver, DependencyResolver>();
        services.AddSingleton<IPackageInstaller, TransactionalPackageInstaller>();
        services.AddSingleton<IPatchProfileManager, PatchProfileManager>();
        services.AddSingleton<IPackageReader, ZipPackageReader>();
        services.AddSingleton<IPackageWriter, ZipPackageWriter>();

        services.AddSingleton<IManifestValidator, ManifestValidator>();
        services.AddSingleton<IBackupManager, BackupManager>();
        services.AddSingleton<IPatchHistoryStore, PatchHistoryStore>();
        services.AddSingleton<ICompatibilityDetector, CompatibilityDetector>();
        services.AddSingleton<IPatchEngine, PatchEngine>();
        services.AddSingleton<IConfigurationPatcher, JsonConfigurationPatcher>();
        services.AddSingleton<AdapterFactory>();

        services.AddSingleton<MainWindow>();
        services.AddSingleton<MainViewModel>();

        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<ApplicationsViewModel>();
        services.AddSingleton<RepositoryViewModel>();
        services.AddSingleton<PackageDetailsViewModel>();
        services.AddSingleton<InstallationWizardViewModel>();
        services.AddSingleton<ProfilesViewModel>();
        services.AddSingleton<HistoryViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<RepositoryManagerViewModel>();

        services.AddSingleton<DashboardView>();
        services.AddSingleton<ApplicationsView>();
        services.AddSingleton<RepositoryView>();
        services.AddSingleton<PackageDetailsView>();
        services.AddSingleton<InstallationWizardView>();
        services.AddSingleton<ProfilesView>();
        services.AddSingleton<HistoryView>();
        services.AddSingleton<SettingsView>();
        services.AddSingleton<RepositoryManagerView>();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var mainWindow = Services.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }
}