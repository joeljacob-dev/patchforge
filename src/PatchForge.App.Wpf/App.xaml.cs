using PatchForge.Core;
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
        Services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        LoggerFactory = Services.GetRequiredService<ILoggerFactory>();
    }

    private static void ConfigureConfiguration()
    {
        Configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
            .Build();
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddLogging(builder =>
        {
            builder.AddConfiguration(Configuration.GetSection("Logging"));
            builder.AddConsole();
        });

        var dataDir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PatchForge");
        System.IO.Directory.CreateDirectory(dataDir);
        services.AddPatchForgeCore($"Data Source={System.IO.Path.Combine(dataDir, "patchforge.db")}");

        services.AddSingleton<IConfiguration>(Configuration);
        services.AddSingleton<Application>(_ => Current);

        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IThemeService, ThemeService>();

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

    }

    private static void LogCrash(Exception ex)
    {
        try
        {
            var logDir = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PatchForge", "logs");
            System.IO.Directory.CreateDirectory(logDir);
            System.IO.File.AppendAllText(System.IO.Path.Combine(logDir, "errors.log"),
                $"[{DateTime.Now:O}] {ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // Logging must never take the app down.
        }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            LogCrash(args.Exception);
            MessageBox.Show($"An unexpected error occurred:\n\n{args.Exception.Message}",
                "PATCHFORGE", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };
        using (var scope = Services.CreateScope())
            DatabaseInitializer.Initialize(scope.ServiceProvider.GetRequiredService<PatchForgeDbContext>());
        var mainWindow = Services.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }
}
