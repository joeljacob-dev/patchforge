using System;
using System.IO;
using System.Text.Json;

namespace TestApp;

class Program
{
    static void Main(string[] args)
    {
        string configPath = Path.Combine(AppContext.BaseDirectory, "config.json");
        if (File.Exists(configPath))
        {
            var json = File.ReadAllText(configPath);
            var config = JsonSerializer.Deserialize<TestAppConfig>(json);
            Console.WriteLine($"TestApp v{config?.Version}");
            Console.WriteLine($"Theme: {config?.Theme}");
            Console.WriteLine($"Dark Mode: {config?.Features?.DarkMode}");
        }
        else
        {
            Console.WriteLine("Config file not found!");
        }
    }
}

class TestAppConfig
{
    public string AppName { get; set; } = "";
    public string Version { get; set; } = "";
    public string Theme { get; set; } = "";
    public int FontSize { get; set; }
    public AppFeatures? Features { get; set; }
}

class AppFeatures
{
    public bool DarkMode { get; set; }
    public bool Notifications { get; set; }
}