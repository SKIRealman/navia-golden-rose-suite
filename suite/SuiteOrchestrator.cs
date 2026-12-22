using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace NaviaGoldenRoseSuite;

public sealed class SuiteOrchestrator : IDisposable
{
    public string RootDir { get; }
    public string ThemeDir => Path.Combine(RootDir, "navia-taskbar-theme");
    public string WallpaperDir => Path.Combine(RootDir, "wallpaper");
    public string DefaultLocalMp4 => Path.Combine(WallpaperDir, "navia_live.mp4");
    public string RoseThumbnailPath => Path.Combine(ThemeDir, "assets", "navia_start_rose_hover.png");
    public string InstalledCursorExe => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NaviaGunbrellaCursor", "NaviaGunbrellaCursor.exe");
    public string PortableCursorExe => File.Exists(Path.Combine(RootDir, "dist", "NaviaGunbrellaCursor.exe"))
        ? Path.Combine(RootDir, "dist", "NaviaGunbrellaCursor.exe")
        : Path.Combine(RootDir, "navia-gunbrella-cursor", "dist", "NaviaGunbrellaCursor.exe");
    public string InstallUiAccessBat => File.Exists(Path.Combine(RootDir, "Install Above Taskbar & Start.bat"))
        ? Path.Combine(RootDir, "Install Above Taskbar & Start.bat")
        : Path.Combine(RootDir, "navia-gunbrella-cursor", "Install Above Taskbar & Start.bat");
    public string WindhawkToggleScript => Path.Combine(ThemeDir, "tools", "Toggle-WindhawkThemes.ps1");

    public SuiteConfig Config { get; }
    public LiveWallpaperEngine Wallpaper { get; } = new();

    public bool IsSuiteActive { get; private set; }
    public event Action<string>? LogLine;

    public SuiteOrchestrator(string rootDir, SuiteConfig config)
    {
        RootDir = rootDir;
        Config = config;
        Directory.CreateDirectory(WallpaperDir);
    }

    private void Log(string msg) => LogLine?.Invoke(msg);

    public bool IsCursorRunning() => Process.GetProcessesByName("NaviaGunbrellaCursor").Length > 0;
    public bool IsUiAccessCursorInstalled() => File.Exists(InstalledCursorExe);

    public (int InstalledCount, int EnabledCount, bool WindhawkExists) InspectWindhawkStatus()
    {
        string[] modIds =
        {
            "windows-11-taskbar-styler",
            "windows-11-start-menu-styler",
            "windows-11-notification-center-styler"
        };
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Windhawk\Engine\Mods", false);
            if (root == null) return (0, 0, false);

            int installed = 0, enabled = 0;
            foreach (string id in modIds)
            {
                using var mk = root.OpenSubKey(id, false);
                if (mk != null)
                {
                    installed++;
                    object? dis = mk.GetValue("Disabled");
                    int disabled = dis is int i ? i : 0;
                    if (disabled == 0) enabled++;
                }
            }
            return (installed, enabled, true);
        }
        catch
        {
            return (0, 0, false);
        }
    }

    public async Task ActivateAllAsync()
    {
        Log("Activating Navia Golden Rose Suite...");

        // 1. Native Windows Champagne-Gold Accents (no Admin needed, instant backup!)
        if (Config.EnableAccent)
        {
            ApplyWindowsAccent(enable: true);
        }

        // 2. Windhawk Golden Rose Themes (all 3 mods + clean Explorer refresh BEFORE attaching wallpaper!)
        bool refreshedExplorer = false;
        if (Config.EnableWindhawk)
        {
            var wh = InspectWindhawkStatus();
            if (wh.WindhawkExists && wh.InstalledCount > 0)
            {
                Log($"Applying Windhawk Golden Rose themes ({wh.InstalledCount}/3 mods)...");
                bool ok = await RunElevatedWindhawkToggleAsync(enable: true, restartExplorer: true);
                refreshedExplorer = ok;
                if (ok) Log("Windhawk Golden Rose themes applied & Explorer refreshed!");
                else Log("Windhawk update skipped or canceled (UAC declined).");
            }
            else
            {
                Log("Windhawk mods not detected in registry — skipping Windhawk step.");
            }
        }

        if (Config.EnableAccent && !refreshedExplorer)
        {
            RefreshExplorerGentle();
            refreshedExplorer = true;
        }

        if (refreshedExplorer)
        {
            // Give the freshly restarted Explorer / Progman shell time to initialize before parenting wallpaper!
            await Task.Delay(1600);
        }

        // 3. Navia Live Wallpaper via Lively Wallpaper (true borderless Windows 11 live wallpaper, zero titlebars!)
        bool wallpaperOk = true;
        if (Config.EnableWallpaper)
        {
            Log("Starting Navia Live Wallpaper...");
            var (ok, msg) = await Wallpaper.StartAsync(Config, DefaultLocalMp4, WallpaperDir, RoseThumbnailPath);
            wallpaperOk = ok;
            Log(msg);
        }

        // 4. Navia Gunbrella Animated Chibi Cursor (signed Program Files UIAccess via Explorer!)
        if (Config.EnableCursor)
        {
            StartNaviaCursor();
        }

        IsSuiteActive = true;
        Config.LastSuiteActive = true;
        Config.Save();
        Log(wallpaperOk
            ? "✦ Navia Golden Rose Suite is ACTIVE!"
            : "✦ Cursor + Shell ACTIVE — install Lively Wallpaper (click button above) for clean borderless live wallpaper!");
    }

    public async Task DeactivateAllAsync()
    {
        Log("Restoring default Windows look...");

        // 1. Stop Navia Gunbrella Cursor & restore Windows cursors immediately!
        StopNaviaCursor();

        // 2. Stop Live Wallpaper (closes Lively wallpaper cleanly & restores static desktop!)
        if (Wallpaper.IsRunning || Config.EnableWallpaper)
        {
            Wallpaper.Stop(stopLively: Config.EnableWallpaper);
            Log("Live Wallpaper stopped & static desktop restored.");
        }

        // 3. Restore original Windows Accent Colors from backup!
        if (Config.EnableAccent)
        {
            ApplyWindowsAccent(enable: false);
        }

        // 4. Disable Windhawk Navia themes & refresh Explorer!
        bool refreshedExplorer = false;
        if (Config.EnableWindhawk)
        {
            var wh = InspectWindhawkStatus();
            if (wh.WindhawkExists && wh.EnabledCount > 0)
            {
                Log("Disabling Windhawk themes (restoring stock Windows taskbar/Start)...");
                bool ok = await RunElevatedWindhawkToggleAsync(enable: false, restartExplorer: true);
                refreshedExplorer = ok;
                if (ok) Log("Windhawk themes disabled & stock Windows shell restored!");
                else Log("Windhawk disable skipped or canceled.");
            }
        }

        if (Config.EnableAccent && !refreshedExplorer)
        {
            RefreshExplorerGentle();
        }

        IsSuiteActive = false;
        Config.LastSuiteActive = false;
        Config.Save();
        Log("Restored default Windows desktop cleanly.");
    }

    public void StartNaviaCursor()
    {
        if (IsCursorRunning())
        {
            Log("Navia Gunbrella Cursor already running.");
            return;
        }

        string? exe = File.Exists(InstalledCursorExe)
            ? InstalledCursorExe
            : (File.Exists(PortableCursorExe) ? PortableCursorExe : null);

        if (exe == null)
        {
            Log("NaviaGunbrellaCursor.exe not found.");
            return;
        }

        try
        {
            // Launch via Explorer ShellExecute so Windows grants TokenUIAccess for Program Files copy!
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{exe}\"",
                UseShellExecute = true
            });
            Log(exe == InstalledCursorExe
                ? "Started Navia Gunbrella Cursor (UI Access — Above Taskbar & Start)."
                : "Started Navia Gunbrella Cursor (Portable mode).");
        }
        catch (Exception ex)
        {
            Log($"Cursor start error: {ex.Message}");
        }
    }

    public void StopNaviaCursor()
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("NaviaGunbrellaCursor"))
            {
                try { p.CloseMainWindow(); } catch { }
            }
            System.Threading.Thread.Sleep(450);
            foreach (var p in Process.GetProcessesByName("NaviaGunbrellaCursor"))
            {
                try { if (!p.HasExited) p.Kill(); } catch { }
            }
        }
        catch { }

        DesktopWallpaperAttach.RestoreSystemCursorsForce();
        Log("Navia Gunbrella Cursor stopped & default Windows cursor restored.");
    }

    private void ApplyWindowsAccent(bool enable)
    {
        string backupPath = Path.Combine(ThemeDir, "backup_windows_colors.json");
        try
        {
            const string persSub = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            const string dwmSub = @"Software\Microsoft\Windows\DWM";
            const string accSub = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";

            if (enable)
            {
                // Save original Windows colors ONCE (never overwrite existing backup!)
                if (!File.Exists(backupPath))
                {
                    BackupCurrentRegistryColors(backupPath, persSub, dwmSub, accSub);
                }

                using (var pers = Registry.CurrentUser.CreateSubKey(persSub))
                {
                    pers.SetValue("AppsUseLightTheme", 0, RegistryValueKind.DWord);
                    pers.SetValue("SystemUsesLightTheme", 0, RegistryValueKind.DWord);
                    pers.SetValue("EnableTransparency", 1, RegistryValueKind.DWord);
                    pers.SetValue("ColorPrevalence", 0, RegistryValueKind.DWord);
                }

                int goldAbgr = BitConverter.ToInt32(new byte[] { 0xD8, 0xA6, 0x34, 0xFF }, 0);
                int velvetInactAbgr = BitConverter.ToInt32(new byte[] { 0x26, 0x1A, 0x0E, 0xFF }, 0);
                int velvetStartAbgr = BitConverter.ToInt32(new byte[] { 0x2C, 0x1E, 0x0F, 0xFF }, 0);
                int goldColorArgb = BitConverter.ToInt32(new byte[] { 0x34, 0xA6, 0xD8, 0xC4 }, 0);

                using (var dwm = Registry.CurrentUser.CreateSubKey(dwmSub))
                {
                    dwm.SetValue("AccentColor", goldAbgr, RegistryValueKind.DWord);
                    dwm.SetValue("AccentColorInactive", velvetInactAbgr, RegistryValueKind.DWord);
                    dwm.SetValue("ColorizationColor", goldColorArgb, RegistryValueKind.DWord);
                    dwm.SetValue("ColorizationAfterglow", goldColorArgb, RegistryValueKind.DWord);
                    dwm.SetValue("ColorPrevalence", 1, RegistryValueKind.DWord);
                }

                byte[] palette =
                {
                    0xFF, 0xF3, 0xC8, 0x00,
                    0xF8, 0xDE, 0x8B, 0x00,
                    0xEB, 0xC5, 0x58, 0x00,
                    0xD8, 0xA6, 0x34, 0x00,
                    0xB4, 0x84, 0x22, 0x00,
                    0x8D, 0x64, 0x18, 0x00,
                    0x63, 0x45, 0x10, 0x00,
                    0x46, 0x30, 0x0C, 0x00
                };
                using (var acc = Registry.CurrentUser.CreateSubKey(accSub))
                {
                    acc.SetValue("AccentColorMenu", goldAbgr, RegistryValueKind.DWord);
                    acc.SetValue("StartColorMenu", velvetStartAbgr, RegistryValueKind.DWord);
                    acc.SetValue("AccentPalette", palette, RegistryValueKind.Binary);
                }

                BroadcastThemeChange();
                Log("Applied Navia Golden Rose Windows accent colors.");
            }
            else
            {
                if (!File.Exists(backupPath))
                {
                    Log("No accent backup file found (keeping current Windows colors).");
                    return;
                }

                using var doc = JsonDocument.Parse(File.ReadAllText(backupPath));
                var root = doc.RootElement;
                RestoreRegGroup(persSub, root, "Personalize");
                RestoreRegGroup(dwmSub, root, "DWM");
                RestoreRegGroup(accSub, root, "ExplorerAccent");
                BroadcastThemeChange();
                Log("Restored your original Windows accent colors.");
            }
        }
        catch (Exception ex)
        {
            Log($"Windows accent step warning: {ex.Message}");
        }
    }

    private static void BackupCurrentRegistryColors(string backupPath, string persSub, string dwmSub, string accSub)
    {
        static Dictionary<string, object?> ReadGroup(string sub, params string[] names)
        {
            var dict = new Dictionary<string, object?>();
            using var k = Registry.CurrentUser.OpenSubKey(sub, false);
            foreach (string n in names)
            {
                object? val = k?.GetValue(n);
                if (val == null)
                    dict[n] = new { Exists = false, Kind = "None", Value = (object?)null };
                else if (val is byte[] bytes)
                    dict[n] = new { Exists = true, Kind = "Binary", Value = Convert.ToBase64String(bytes) };
                else
                    dict[n] = new { Exists = true, Kind = "DWord", Value = Convert.ToInt64(val) };
            }
            return dict;
        }

        var obj = new
        {
            SavedAtUtc = DateTime.UtcNow.ToString("o"),
            Personalize = ReadGroup(persSub, "AppsUseLightTheme", "SystemUsesLightTheme", "EnableTransparency", "ColorPrevalence"),
            DWM = ReadGroup(dwmSub, "AccentColor", "AccentColorInactive", "ColorizationColor", "ColorizationAfterglow", "ColorPrevalence"),
            ExplorerAccent = ReadGroup(accSub, "AccentColorMenu", "StartColorMenu", "AccentPalette")
        };
        Directory.CreateDirectory(Path.GetDirectoryName(backupPath)!);
        File.WriteAllText(backupPath, JsonSerializer.Serialize(obj, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void RestoreRegGroup(string subKey, JsonElement root, string groupName)
    {
        if (!root.TryGetProperty(groupName, out var grp)) return;
        using var k = Registry.CurrentUser.CreateSubKey(subKey);
        foreach (var prop in grp.EnumerateObject())
        {
            bool exists = prop.Value.TryGetProperty("Exists", out var exEl) && exEl.GetBoolean();
            if (!exists)
            {
                k.DeleteValue(prop.Name, false);
                continue;
            }
            string kind = prop.Value.GetProperty("Kind").GetString() ?? "DWord";
            if (kind == "Binary")
            {
                byte[] bytes = Convert.FromBase64String(prop.Value.GetProperty("Value").GetString() ?? "");
                k.SetValue(prop.Name, bytes, RegistryValueKind.Binary);
            }
            else
            {
                long v = prop.Value.GetProperty("Value").GetInt64();
                int dw = unchecked((int)(uint)(v & 0xFFFFFFFFL));
                k.SetValue(prop.Name, dw, RegistryValueKind.DWord);
            }
        }
    }

    private static void BroadcastThemeChange()
    {
        DesktopWallpaperAttach.SendMessageTimeout(DesktopWallpaperAttach.HWND_BROADCAST, DesktopWallpaperAttach.WM_SETTINGCHANGE, UIntPtr.Zero, "ImmersiveColorSet", 2, 1500, out _);
        DesktopWallpaperAttach.SendMessageTimeout(DesktopWallpaperAttach.HWND_BROADCAST, DesktopWallpaperAttach.WM_SETTINGCHANGE, UIntPtr.Zero, "WindowsThemeElement", 2, 1500, out _);
    }

    private static void RefreshExplorerGentle()
    {
        try
        {
            foreach (string name in new[] { "StartMenuExperienceHost", "ShellExperienceHost", "explorer" })
            {
                foreach (var p in Process.GetProcessesByName(name))
                {
                    try { p.Kill(); } catch { }
                }
            }
            System.Threading.Thread.Sleep(1100);
            if (Process.GetProcessesByName("explorer").Length == 0)
            {
                Process.Start("explorer.exe");
            }
        }
        catch { }
    }

    private async Task<bool> RunElevatedWindhawkToggleAsync(bool enable, bool restartExplorer)
    {
        if (!File.Exists(WindhawkToggleScript)) return false;

        string reportPath = Path.Combine(Path.GetTempPath(), $"navia_wh_report_{Guid.NewGuid():N}.json");
        string action = enable ? "Enable" : "Disable";
        string restartFlag = restartExplorer ? " -RestartExplorer" : "";
        string args = $"-NoProfile -ExecutionPolicy Bypass -File \"{WindhawkToggleScript}\" -Action {action} -ThemeDir \"{ThemeDir}\"{restartFlag} -ReportPath \"{reportPath}\"";

        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = args,
                Verb = "runas",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });
            if (proc == null) return false;
            await proc.WaitForExitAsync();

            if (File.Exists(reportPath))
            {
                try
                {
                    string txt = File.ReadAllText(reportPath);
                    using var doc = JsonDocument.Parse(txt);
                    if (doc.RootElement.TryGetProperty("Missing", out var miss) && miss.GetArrayLength() > 0)
                    {
                        var names = new List<string>();
                        foreach (var el in miss.EnumerateArray()) names.Add(el.GetString() ?? "");
                        Log($"Note — install in Windhawk to also theme: {string.Join(", ", names)}");
                    }
                }
                catch { }
                try { File.Delete(reportPath); } catch { }
            }

            return proc.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        Wallpaper.Dispose();
    }
}
