using Microsoft.UI.Xaml;
using Microsoft.Extensions.DependencyInjection;
using PatchForge.Core.Services;
using PatchForge.Core.Data;

namespace PatchForge.App;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    public App()
    {
        this.InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var services = new ServiceCollection();
        ConfigureServices(services);
        Services = services.BuildServiceProvider();

        var window = Services.GetRequiredService<MainWindow>();
        window.Activate();
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<MainWindow>();
        services.AddSingleton<AppDiscoveryService>();
        services.AddSingleton<ManifestValidator>();
        services.AddSingleton<BackupManager>();
        services.AddSingleton<PatchHistoryStore>();
        services.AddSingleton<CompatibilityDetector>();
        services.AddSingleton<PatchEngine>();

        services.AddDbContext<PatchForgeDbContext>(options =>
            options.UseSqlite("Data Source=patchforge.db"));
    }
}