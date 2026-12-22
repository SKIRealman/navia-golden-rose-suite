using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace NaviaGoldenRoseSuite;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        // Resolve project root containing navia-taskbar-theme\ and dist\.
        string rootDir = ResolveProjectRoot();
        var config = SuiteConfig.Load();

        if (args.Length >= 2 && args[0] == "--test-ui")
        {
            return RunUiSelfTest(rootDir, config, args[1]);
        }

        if (args.Length >= 1 && args[0] == "--apply-wallpaper")
        {
            using var wpOrch = new SuiteOrchestrator(rootDir, config);
            var (ok, msg) = wpOrch.Wallpaper.StartAsync(config, wpOrch.DefaultLocalMp4, wpOrch.WallpaperDir, wpOrch.RoseThumbnailPath).GetAwaiter().GetResult();
            Console.WriteLine($"APPLY_WALLPAPER ok={ok} | {msg}");
            // Detach without closing Lively on process exit!
            wpOrch.Wallpaper.Stop(stopLively: false);
            return ok ? 0 : 1;
        }

        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Global\\NaviaGoldenRoseSuite_ShowWindow");
        using var mutex = new Mutex(true, "Global\\NaviaGoldenRoseSuite_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            // Bring the already-open buttons window right back to the front instead of silently exiting!
            try { showEvent.Set(); } catch { }
            return 0;
        }

        using var orchestrator = new SuiteOrchestrator(rootDir, config);
        // Clean up any leftover Edge --app wallpaper windows from earlier builds on launch!
        LiveWallpaperEngine.CleanupLegacyEdgeWallpaperWindows();
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { orchestrator.Wallpaper.Stop(stopLively: false); } catch { }
            if (!orchestrator.IsCursorRunning())
            {
                DesktopWallpaperAttach.RestoreSystemCursorsForce();
            }
        };

        using var form = new MainForm(orchestrator, headlessTestMode: false, showSignal: showEvent);
        Application.Run(form);
        return 0;
    }

    private static int RunUiSelfTest(string rootDir, SuiteConfig config, string outDir)
    {
        Directory.CreateDirectory(outDir);

        bool ytOk = LiveWallpaperEngine.TryParseYouTubeUrl(config.YouTubeUrl, out string vid, out int sec);
        var desk = DesktopWallpaperAttach.DiscoverDesktopLayer(spawnWorkerW: false);
        var lively = LiveWallpaperEngine.DetectLively();
        Console.WriteLine($"YouTube parse: ok={ytOk} | videoId={vid} | startSec={sec}");
        Console.WriteLine($"Lively Wallpaper: installed={lively.IsInstalled} | cli={lively.CliExePath ?? "(none)"} | storeOnly={lively.IsStoreInstall}");
        Console.WriteLine($"Desktop layer: Progman=0x{desk.Progman:X} | ShellDefView=0x{desk.ShellDefView:X} | WorkerW=0x{desk.WorkerW:X} | Is24H2Raised={desk.IsRaisedDesktop24H2}");

        using var orch = new SuiteOrchestrator(rootDir, config);
        string pkgDir = LiveWallpaperEngine.WriteLivelyYouTubePackage(orch.WallpaperDir, lively, config.YouTubeUrl, orch.RoseThumbnailPath);
        Console.WriteLine($"Lively Package Ready: {pkgDir} (LivelyInfo.json exists={File.Exists(Path.Combine(pkgDir, "LivelyInfo.json"))})");
        var wh = orch.InspectWindhawkStatus();
        Console.WriteLine($"Suite Root: {rootDir} | WindhawkFound={wh.WindhawkExists} | InstalledMods={wh.InstalledCount}");

        using var form = new MainForm(orch, headlessTestMode: true);
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(-32000, -32000);
        form.Show();
        Application.DoEvents();
        using var bmp = new Bitmap(form.Width, form.Height, PixelFormat.Format32bppArgb);
        form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
        form.Hide();
        string uiShot = Path.Combine(outDir, "suite_ui_preview.png");
        bmp.Save(uiShot, ImageFormat.Png);
        Console.WriteLine($"Saved UI preview: {uiShot}");

        return (ytOk && vid == "PAfQCiR5zgc" && sec == 10) ? 0 : 2;
    }

    private static string ResolveProjectRoot()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 6; i++)
        {
            if (Directory.Exists(Path.Combine(dir, "navia-taskbar-theme")))
            {
                return dir;
            }
            string? parent = Directory.GetParent(dir)?.FullName;
            if (string.IsNullOrEmpty(parent)) break;
            dir = parent;
        }
        return AppContext.BaseDirectory;
    }
}
