using Microsoft.Win32;
using PatchForge.Core.Models;

namespace PatchForge.Core.Services;

public interface IAppDiscoveryService
{
    Task<List<InstalledApp>> GetInstalledAppsAsync();
    Task RefreshAsync();
}

public class AppDiscoveryService : IAppDiscoveryService
{
    private List<InstalledApp>? _cachedApps;
    private readonly object _lock = new();

    public async Task<List<InstalledApp>> GetInstalledAppsAsync()
    {
        if (_cachedApps != null)
            return _cachedApps;

        return await Task.Run(() =>
        {
            lock (_lock)
            {
                if (_cachedApps != null)
                    return _cachedApps;

                var apps = new List<InstalledApp>();

                ScanUninstallKey(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", apps, false);
                ScanUninstallKey(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", apps, false);
                ScanUninstallKey(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", apps, false);
                ScanUninstallKey(Registry.CurrentUser, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", apps, false);

                _cachedApps = apps.DistinctBy(a => a.Id).OrderBy(a => a.Name).ToList();
                return _cachedApps;
            }
        });
    }

    private void ScanUninstallKey(RegistryKey baseKey, string subKeyPath, List<InstalledApp> apps, bool isStoreApp)
    {
        using var key = baseKey.OpenSubKey(subKeyPath, false);
        if (key == null) return;

        foreach (var subKeyName in key.GetSubKeyNames())
        {
            using var subKey = key.OpenSubKey(subKeyName, false);
            if (subKey == null) continue;

            var displayName = subKey.GetValue("DisplayName") as string;
            if (string.IsNullOrWhiteSpace(displayName)) continue;

            var systemComponent = subKey.GetValue("SystemComponent") as int? ?? 0;
            if (systemComponent == 1) continue;

            var parentKeyName = subKey.GetValue("ParentKeyName") as string;
            if (!string.IsNullOrWhiteSpace(parentKeyName)) continue;

            var version = subKey.GetValue("DisplayVersion") as string ?? "Unknown";
            var publisher = subKey.GetValue("Publisher") as string ?? "Unknown";
            var installLocation = subKey.GetValue("InstallLocation") as string ?? string.Empty;
            var uninstallString = subKey.GetValue("UninstallString") as string;

            string executablePath = FindExecutable(installLocation, displayName, subKey);

            var app = new InstalledApp(
                Id: subKeyName,
                Name: displayName,
                Version: version,
                Publisher: publisher,
                InstallPath: installLocation,
                ExecutablePath: executablePath,
                IsStoreApp: isStoreApp,
                UninstallString: uninstallString);

            apps.Add(app);
        }
    }

    private string FindExecutable(string installLocation, string displayName, RegistryKey subKey)
    {
        if (!string.IsNullOrEmpty(installLocation) && Directory.Exists(installLocation))
        {
            var exes = Directory.GetFiles(installLocation, "*.exe", SearchOption.TopDirectoryOnly);
            if (exes.Length > 0)
                return exes[0];

            exes = Directory.GetFiles(installLocation, "*.exe", SearchOption.AllDirectories);
            if (exes.Length > 0)
                return exes.FirstOrDefault(e => Path.GetFileNameWithoutExtension(e).Contains(displayName, StringComparison.OrdinalIgnoreCase)) ?? exes[0];
        }

        var appPath = subKey.GetValue("InstallLocation") as string;
        if (!string.IsNullOrEmpty(appPath) && Directory.Exists(appPath))
        {
            var exes = Directory.GetFiles(appPath, "*.exe", SearchOption.AllDirectories);
            if (exes.Length > 0)
                return exes[0];
        }

        return string.Empty;
    }

    public Task RefreshAsync()
    {
        _cachedApps = null;
        return GetInstalledAppsAsync();
    }
}