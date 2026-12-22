using System;
using System.IO;
using System.Text.Json;

namespace NaviaGoldenRoseSuite;

public sealed class SuiteConfig
{
    public string YouTubeUrl { get; set; } = "https://www.youtube.com/watch?v=PAfQCiR5zgc&t=10s";
    public string LocalVideoPath { get; set; } = "";
    public bool EnableCursor { get; set; } = true;
    public bool EnableWallpaper { get; set; } = true;
    public bool EnableAccent { get; set; } = true;
    public bool EnableWindhawk { get; set; } = true;
    public bool AutoPauseOnFullscreen { get; set; } = true;
    public bool LastSuiteActive { get; set; } = false;

    private static string ConfigPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "NaviaGoldenRoseSuite",
        "config.json");

    public static SuiteConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                string json = File.ReadAllText(ConfigPath);
                var cfg = JsonSerializer.Deserialize<SuiteConfig>(json);
                if (cfg != null) return cfg;
            }
        }
        catch { }
        return new SuiteConfig();
    }

    public void Save()
    {
        try
        {
            string? dir = Path.GetDirectoryName(ConfigPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var opts = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(this, opts));
        }
        catch { }
    }
}
