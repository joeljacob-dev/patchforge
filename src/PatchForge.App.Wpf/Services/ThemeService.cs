using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace PatchForge.App.Wpf.Services;

public interface IThemeService
{
    string CurrentTheme { get; }
    void SetTheme(string theme);
    void ToggleTheme();
}

public class ThemeService : IThemeService
{
    private readonly Application _application;

    public ThemeService(Application application)
    {
        _application = application;
        CurrentTheme = LoadTheme();
        ApplyTheme(CurrentTheme);
    }

    public string CurrentTheme { get; private set; }

    public void SetTheme(string theme)
    {
        CurrentTheme = theme;
        SaveTheme(theme);
        ApplyTheme(theme);
    }

    public void ToggleTheme()
    {
        var newTheme = CurrentTheme == "Light" ? "Dark" : "Light";
        SetTheme(newTheme);
    }

    private static string LoadTheme()
    {
        var settingsPath = System.IO.Path.Combine(
            System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
            "PatchForge",
            "settings.json");

        if (System.IO.File.Exists(settingsPath))
        {
            try
            {
                var json = System.IO.File.ReadAllText(settingsPath);
                var doc = System.Text.Json.JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("theme", out var themeProp))
                {
                    return themeProp.GetString() ?? "Light";
                }
            }
            catch
            {
                // Ignore errors, use default
            }
        }

        return "Light";
    }

    private static void SaveTheme(string theme)
    {
        var settingsDir = System.IO.Path.Combine(
            System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
            "PatchForge");

        if (!System.IO.Directory.Exists(settingsDir))
        {
            System.IO.Directory.CreateDirectory(settingsDir);
        }

        var settingsPath = System.IO.Path.Combine(settingsDir, "settings.json");
        var json = System.Text.Json.JsonSerializer.Serialize(new { theme }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        System.IO.File.WriteAllText(settingsPath, json);
    }

    private void ApplyTheme(string theme)
    {
        var themeUri = theme == "Dark"
            ? new Uri("pack://application:,,,/PatchForge.App.Wpf;component/Themes/Dark.xaml", UriKind.Absolute)
            : new Uri("pack://application:,,,/PatchForge.App.Wpf;component/Themes/Light.xaml", UriKind.Absolute);

        var themeDict = new ResourceDictionary { Source = themeUri };

        // Remove existing theme dictionaries
        var toRemove = _application.Resources.MergedDictionaries
            .Where(d => d.Source != null && d.Source.ToString()?.Contains("Themes/") == true)
            .ToList();
        foreach (var d in toRemove)
        {
            _application.Resources.MergedDictionaries.Remove(d);
        }

        _application.Resources.MergedDictionaries.Add(themeDict);
    }
}
