using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PatchForge.Core.Adapters;
using PatchForge.Core.Data;
using PatchForge.Core.Models;
using PatchForge.Core.Packaging;
using PatchForge.Core.Services;

namespace PatchForge.Core;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPatchForgeCore(this IServiceCollection services, string connectionString = "Data Source=patchforge.db")
    {
        services.AddDbContext<PatchForgeDbContext>(options =>
            options.UseSqlite(connectionString));

        services.AddSingleton<IAppDiscoveryService, AppDiscoveryService>();
        services.AddSingleton<IManifestValidator, ManifestValidator>();
        services.AddSingleton<IBackupManager, BackupManager>();
        services.AddSingleton<IPatchHistoryStore, PatchHistoryStore>();
        services.AddSingleton<ICompatibilityDetector, CompatibilityDetector>();
        services.AddSingleton<IPatchEngine, PatchEngine>();
        services.AddSingleton<AdapterFactory>();
        services.AddSingleton<IConfigurationPatcher, JsonConfigurationPatcher>();
        services.AddSingleton<IPackageSigningService, PackageSigningService>();
        services.AddSingleton<IPackageTrustService, PackageTrustService>();
        services.AddSingleton<IPackageReader>(sp =>
        {
            var signingService = sp.GetRequiredService<IPackageSigningService>();
            return new ZipPackageReader(signingService);
        });
        services.AddSingleton<IPackageWriter>(sp =>
        {
            var signingService = sp.GetRequiredService<IPackageSigningService>();
            return new ZipPackageWriter(signingService);
        });
        services.AddSingleton<IPatchRepository, LocalPatchRepository>();
        services.AddSingleton<IRemoteRepositoryClient, HttpRemoteRepositoryClient>();
        services.AddSingleton<IRemoteRepositoryService, RemoteRepositoryService>();
        services.AddSingleton<IDependencyResolver, DependencyResolver>();
        services.AddSingleton<IPackageInstaller, TransactionalPackageInstaller>();
        services.AddSingleton<IPatchProfileManager, PatchProfileManager>();

        return services;
    }
}