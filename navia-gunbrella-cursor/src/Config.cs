using System;
using System.IO;
using System.Text.Json;

namespace NaviaGunbrellaCursor;

public enum SwingFeel
{
    Soft,
    Normal,
    Wild
}

public sealed class AppConfig
{
    public double Scale { get; set; } = 1.0;
    public bool HideSystemCursor { get; set; } = true;
    public bool ClickSparkles { get; set; } = true;
    public bool PauseWhenDisabled { get; set; } = false;
    public bool Enabled { get; set; } = true;
    public SwingFeel SwingFeel { get; set; } = SwingFeel.Normal;
    public int TargetFps { get; set; } = 60;

    private static string ConfigPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "NaviaGunbrellaCursor",
        "config.json");

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                var cfg = JsonSerializer.Deserialize<AppConfig>(json);
                if (cfg != null)
                {
                    cfg.Scale = Math.Clamp(cfg.Scale, 0.5, 2.2);
                    cfg.TargetFps = Math.Clamp(cfg.TargetFps, 30, 144);
                    return cfg;
                }
            }
        }
        catch
        {
            // Fall back to defaults on unreadable config.
        }
        return new AppConfig();
    }

    public void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(ConfigPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            var options = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(this, options));
        }
        catch
        {
            // Non-fatal if settings directory cannot be written.
        }
    }
}
