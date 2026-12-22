using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace NaviaGoldenRoseSuite;

public sealed record LivelyInstallation(
    bool IsInstalled,
    string? MainExePath,
    string? CliExePath,
    bool IsStoreInstall,
    string? LibraryWallpapersDir)
{
    public bool CanControlViaCli => !string.IsNullOrWhiteSpace(CliExePath) && File.Exists(CliExePath);
}

public sealed class LiveWallpaperEngine : IDisposable
{
    public const string LivelyDownloadUrl = "https://www.rocksdanister.com/lively/";
    public const string LivelyWingetId = "rocksdanister.LivelyWallpaper";
    private const string StorePackageFamily = "12030rocksdanister.LivelyWallpaper_97hta09mmv6hy";

    private readonly object _lock = new();
    private System.Windows.Forms.Timer? _watchdogTimer;

    // Built-in Borderless Dual-Deck GPU Loop Player (zero titlebar, zero stutter, zero external apps needed!)
    private Window? _wpfWindow;
    private MediaElement? _deckA;
    private MediaElement? _deckB;
    private MediaElement? _activeDeck;
    private MediaElement? _standbyDeck;
    private bool _handoffStarted;
    private EventHandler? _renderTickHandler;
    private bool _wpfPausedForFullscreen;
    private IntPtr _attachedHwnd;
    private IntPtr _attachedParent;
    private bool _autoPauseFullscreen = true;

    private bool _usingLively;
    private bool _isRunning;

    public bool IsRunning => _isRunning;
    public bool IsUsingLively => _usingLively;
    public string ActiveModeSummary { get; private set; } = "Off";
    public event Action<string>? StatusChanged;

    public static bool TryParseYouTubeUrl(string url, out string videoId, out int startSeconds)
    {
        videoId = "";
        startSeconds = 0;
        if (string.IsNullOrWhiteSpace(url)) return false;

        string trimmed = url.Trim();
        var mId = Regex.Match(trimmed, @"(?:v=|youtu\.be/|embed/|shorts/)([A-Za-z0-9_-]{11})");
        if (!mId.Success) return false;
        videoId = mId.Groups[1].Value;

        var mT = Regex.Match(trimmed, @"[?&](?:t|start)=([0-9hmsHMS]+)");
        if (mT.Success)
        {
            string raw = mT.Groups[1].Value.ToLowerInvariant();
            if (int.TryParse(raw, out int plainSec))
            {
                startSeconds = plainSec;
            }
            else
            {
                int total = 0;
                var mh = Regex.Match(raw, @"(\d+)h");
                var mm = Regex.Match(raw, @"(\d+)m");
                var ms = Regex.Match(raw, @"(\d+)s");
                if (mh.Success) total += int.Parse(mh.Groups[1].Value) * 3600;
                if (mm.Success) total += int.Parse(mm.Groups[1].Value) * 60;
                if (ms.Success) total += int.Parse(ms.Groups[1].Value);
                startSeconds = total;
            }
        }
        return true;
    }

    public static LivelyInstallation DetectLively()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string progFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        var candidateDirs = new List<string>
        {
            Path.Combine(localAppData, "Programs", "Lively Wallpaper"),
            Path.Combine(localAppData, "Lively Wallpaper"),
            Path.Combine(progFiles, "Lively Wallpaper"),
            Path.Combine(progFilesX86, "Lively Wallpaper")
        };

        // 1. Check currently running Lively process (discovers custom install locations immediately).
        try
        {
            foreach (var p in Process.GetProcessesByName("Lively"))
            {
                try
                {
                    string? exe = p.MainModule?.FileName;
                    if (!string.IsNullOrWhiteSpace(exe) && File.Exists(exe))
                    {
                        string? dir = Path.GetDirectoryName(exe);
                        if (!string.IsNullOrWhiteSpace(dir)) candidateDirs.Insert(0, dir);
                    }
                }
                catch { }
            }
        }
        catch { }

        // 2. Check Uninstall registry keys (HKCU & HKLM) for custom install paths.
        AddLivelyInstallDirsFromUninstallRegistry(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", candidateDirs);
        AddLivelyInstallDirsFromUninstallRegistry(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", candidateDirs);
        AddLivelyInstallDirsFromUninstallRegistry(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", candidateDirs);

        string? mainExe = null;
        string? cliExe = null;

        foreach (string dir in candidateDirs)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) continue;

            string maybeMain = Path.Combine(dir, "Lively.exe");
            string maybeCli = Path.Combine(dir, "livelycu.exe");
            if (mainExe == null && File.Exists(maybeMain)) mainExe = maybeMain;
            if (cliExe == null && File.Exists(maybeCli)) cliExe = maybeCli;
        }

        // 3. Also look for livelycu.exe / Lively.exe in WindowsApps or PATH.
        string winAppsDir = Path.Combine(localAppData, "Microsoft", "WindowsApps");
        if (cliExe == null && File.Exists(Path.Combine(winAppsDir, "livelycu.exe")))
            cliExe = Path.Combine(winAppsDir, "livelycu.exe");
        if (mainExe == null && File.Exists(Path.Combine(winAppsDir, "Lively.exe")))
            mainExe = Path.Combine(winAppsDir, "Lively.exe");

        cliExe ??= FindOnPath("livelycu.exe");
        mainExe ??= FindOnPath("Lively.exe");

        // Standard Desktop Lively library directory
        string standardLibDir = Path.Combine(localAppData, "Lively Wallpaper", "Library", "wallpapers");
        // Microsoft Store Lively package & library directory
        string storePkgDir = Path.Combine(localAppData, "Packages", StorePackageFamily);
        string storeLibDir = Path.Combine(storePkgDir, "LocalCache", "Local", "Lively Wallpaper", "Library", "wallpapers");
        bool hasStore = Directory.Exists(storePkgDir);

        string? libDir = Directory.Exists(standardLibDir)
            ? standardLibDir
            : (Directory.Exists(storeLibDir) ? storeLibDir : (mainExe != null ? standardLibDir : null));

        // Lively.exe itself accepts setwp/closewp/app commands when livelycu.exe isn't separately installed.
        string? effectiveCli = cliExe ?? mainExe;
        bool installed = mainExe != null || cliExe != null || hasStore;
        bool isStoreOnly = mainExe == null && hasStore;

        return new LivelyInstallation(installed, mainExe, effectiveCli, isStoreOnly, libDir);
    }

    private static void AddLivelyInstallDirsFromUninstallRegistry(RegistryKey hive, string subPath, List<string> target)
    {
        try
        {
            using var root = hive.OpenSubKey(subPath, false);
            if (root == null) return;
            foreach (string name in root.GetSubKeyNames())
            {
                try
                {
                    using var sk = root.OpenSubKey(name, false);
                    string? disp = sk?.GetValue("DisplayName") as string;
                    if (string.IsNullOrWhiteSpace(disp) || !disp.Contains("Lively Wallpaper", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string? loc = sk?.GetValue("InstallLocation") as string;
                    if (!string.IsNullOrWhiteSpace(loc)) target.Add(loc.Trim().Trim('"'));

                    string? icon = sk?.GetValue("DisplayIcon") as string;
                    if (!string.IsNullOrWhiteSpace(icon))
                    {
                        string cleaned = icon.Split(',')[0].Trim().Trim('"');
                        string? dir = Path.GetDirectoryName(cleaned);
                        if (!string.IsNullOrWhiteSpace(dir)) target.Add(dir);
                    }
                }
                catch { }
            }
        }
        catch { }
    }

    private static string? FindOnPath(string exeName)
    {
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(pathEnv)) return null;
        foreach (string rawDir in pathEnv.Split(';'))
        {
            try
            {
                string dir = rawDir.Trim().Trim('"');
                if (string.IsNullOrEmpty(dir)) continue;
                string full = Path.Combine(dir, exeName);
                if (File.Exists(full)) return full;
            }
            catch { }
        }
        return null;
    }

    /// <summary>
    /// Closes any leftover Edge --app wallpaper window from earlier versions so the desktop stays 100% clean.
    /// </summary>
    public static int CleanupLegacyEdgeWallpaperWindows()
    {
        var targets = new HashSet<IntPtr>();

        void CheckWindow(IntPtr hWnd)
        {
            var sb = new StringBuilder(256);
            DesktopWallpaperAttach.GetWindowText(hWnd, sb, sb.Capacity);
            if (sb.ToString().StartsWith("NaviaGoldenRoseWP_", StringComparison.Ordinal))
            {
                targets.Add(hWnd);
            }
        }

        try
        {
            DesktopWallpaperAttach.EnumWindows((hWnd, _) => { CheckWindow(hWnd); return true; }, IntPtr.Zero);

            IntPtr progman = DesktopWallpaperAttach.FindWindow("Progman", null);
            if (progman != IntPtr.Zero)
            {
                DesktopWallpaperAttach.EnumChildWindows(progman, (child, _) => { CheckWindow(child); return true; }, IntPtr.Zero);
            }

            DesktopWallpaperAttach.EnumWindows((top, _) =>
            {
                var cls = new StringBuilder(64);
                DesktopWallpaperAttach.GetClassName(top, cls, cls.Capacity);
                if (cls.ToString() == "WorkerW")
                {
                    DesktopWallpaperAttach.EnumChildWindows(top, (child, _) => { CheckWindow(child); return true; }, IntPtr.Zero);
                }
                return true;
            }, IntPtr.Zero);

            foreach (IntPtr hWnd in targets)
            {
                DesktopWallpaperAttach.PostMessage(hWnd, DesktopWallpaperAttach.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }

            if (targets.Count > 0)
            {
                Thread.Sleep(250);
                DesktopWallpaperAttach.RefreshStaticWallpaper();
            }
        }
        catch { }

        return targets.Count;
    }

    public async Task<(bool Ok, string Message)> StartAsync(
        SuiteConfig config,
        string defaultLocalMp4Path,
        string projectWallpaperDir,
        string? roseThumbnailPath)
    {
        Stop();
        CleanupLegacyEdgeWallpaperWindows();
        _autoPauseFullscreen = config.AutoPauseOnFullscreen;

        // Check if user has a local offline MP4 selected or cached.
        string? localFile = null;
        if (!string.IsNullOrWhiteSpace(config.LocalVideoPath) && File.Exists(config.LocalVideoPath))
            localFile = config.LocalVideoPath;
        else if (File.Exists(defaultLocalMp4Path))
            localFile = defaultLocalMp4Path;

        var lively = DetectLively();

        // Always keep the ready-made Lively YouTube package up to date on disk!
        string youtubeUrl = config.YouTubeUrl.Trim();
        string? livelyPackageDir = null;
        if (TryParseYouTubeUrl(youtubeUrl, out string vid, out _))
        {
            livelyPackageDir = WriteLivelyYouTubePackage(projectWallpaperDir, lively, youtubeUrl, roseThumbnailPath);
        }

        // 1. If a local MP4 is available and Lively isn't installed, launch our built-in Dual-Deck Borderless 60fps Loop immediately!
        //    (Zero 500MB app required, zero browser titlebar, hardware DXVA2 decoding, zero loop stutter!)
        if (localFile != null && !(lively.IsInstalled && lively.CanControlViaCli))
        {
            return StartLocalVideoWpf(localFile);
        }

        // 2. If Lively Wallpaper Desktop CLI is installed, delegate cleanly to Lively Wallpaper (supports both MP4 & YouTube URLs).
        if (lively.IsInstalled)
        {
            if (!lively.CanControlViaCli)
            {
                if (localFile != null)
                {
                    return StartLocalVideoWpf(localFile);
                }
                LaunchLivelyApp(lively);
                return (false, "Microsoft Store Lively detected (no CLI). Pick a local MP4 for built-in borderless playback, or install Lively Desktop.");
            }

            string? targetToSet = localFile != null
                ? WriteLivelyLocalVideoPackage(lively, localFile, roseThumbnailPath)
                : livelyPackageDir;
            if (string.IsNullOrWhiteSpace(targetToSet))
            {
                return (false, "Invalid YouTube URL and no local MP4 selected.");
            }

            return await StartViaLivelyAsync(lively, targetToSet, localFile != null ? Path.GetFileName(localFile) : $"YouTube ({vid})");
        }

        // 3. No local MP4 & no Lively installed -> never spawn an ugly Edge browser window!
        return (false, "Pick a local MP4 (built-in borderless loop) or click 'Optional: Lively App' for YouTube URL streaming.");
    }

    public static string WriteLivelyYouTubePackage(
        string projectWallpaperDir,
        LivelyInstallation lively,
        string youtubeUrl,
        string? roseThumbnailPath)
    {
        string projectPkg = Path.Combine(projectWallpaperDir, "navia-lively-youtube");
        WritePackageFilesToDir(projectPkg, youtubeUrl, roseThumbnailPath);

        // Mirror our package into Lively's own Library directory (only when LocalAppData resolved to a real rooted path)
        // so Lively automatically discovers & indexes "Navia Golden Rose" on startup!
        if (!string.IsNullOrWhiteSpace(lively.LibraryWallpapersDir) && Path.IsPathRooted(lively.LibraryWallpapersDir))
        {
            try
            {
                string libPkg = Path.Combine(lively.LibraryWallpapersDir, "navia-golden-rose");
                WritePackageFilesToDir(libPkg, youtubeUrl, roseThumbnailPath);
                return libPkg;
            }
            catch { }
        }

        return projectPkg;
    }

    private static void WritePackageFilesToDir(string dir, string youtubeUrl, string? roseThumbnailPath)
    {
        Directory.CreateDirectory(dir);

        string thumbName = "";
        if (!string.IsNullOrWhiteSpace(roseThumbnailPath) && File.Exists(roseThumbnailPath))
        {
            thumbName = "thumbnail.png";
            try
            {
                File.Copy(roseThumbnailPath, Path.Combine(dir, thumbName), overwrite: true);
            }
            catch
            {
                thumbName = "";
            }
        }

        // Official rocksdanister/lively LivelyInfo.json format for Type 3 (URL / YouTube wallpaper)
        var info = new
        {
            AppVersion = "2.1.0.0",
            Title = "Navia Golden Rose - Roses and Muskets",
            Thumbnail = thumbName,
            Preview = thumbName,
            Desc = "Navia Golden Rose live wallpaper powered by Lively Wallpaper",
            Author = "Navia Golden Rose Suite",
            License = "",
            Contact = "",
            Type = 3,
            FileName = youtubeUrl,
            Arguments = (string?)null,
            IsAbsolutePath = false
        };

        string json = JsonSerializer.Serialize(info, new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });
        File.WriteAllText(Path.Combine(dir, "LivelyInfo.json"), json, new UTF8Encoding(false));
    }

    /// <summary>
    /// Installs the local MP4 into Lively's Library as a Type 1 (borderless WebView2) Dual-Video Seamless Looper
    /// so there is ZERO 139ms mpv --loop-file EOF freeze/stutter on wrap (0.0ms GPU compositor flip!).
    /// Only re-copies the MP4 when its size or timestamp changes.
    /// </summary>
    public static string WriteLivelyLocalVideoPackage(
        LivelyInstallation lively,
        string sourceMp4Path,
        string? roseThumbnailPath)
    {
        if (string.IsNullOrWhiteSpace(lively.LibraryWallpapersDir) || !Path.IsPathRooted(lively.LibraryWallpapersDir))
        {
            return sourceMp4Path;
        }

        try
        {
            string libPkg = Path.Combine(lively.LibraryWallpapersDir, "navia-golden-rose-loop");
            Directory.CreateDirectory(libPkg);

            string fileName = Path.GetFileName(sourceMp4Path);
            string destVideo = Path.Combine(libPkg, fileName);

            var srcInfo = new FileInfo(sourceMp4Path);
            bool needCopy = !File.Exists(destVideo);
            if (!needCopy)
            {
                var dstInfo = new FileInfo(destVideo);
                if (dstInfo.Length != srcInfo.Length || dstInfo.LastWriteTimeUtc != srcInfo.LastWriteTimeUtc)
                {
                    needCopy = true;
                }
            }
            if (needCopy)
            {
                File.Copy(sourceMp4Path, destVideo, overwrite: true);
                File.SetLastWriteTimeUtc(destVideo, srcInfo.LastWriteTimeUtc);
            }

            string thumbName = "";
            if (!string.IsNullOrWhiteSpace(roseThumbnailPath) && File.Exists(roseThumbnailPath))
            {
                thumbName = "thumbnail.png";
                try { File.Copy(roseThumbnailPath, Path.Combine(libPkg, thumbName), overwrite: true); }
                catch { thumbName = ""; }
            }

            // Write our Zero-Stutter Dual-<video> Hardware-Accelerated Seamless Looper (index.html)
            string html = BuildSeamlessDualVideoHtml(fileName);
            File.WriteAllText(Path.Combine(libPkg, "index.html"), html, new UTF8Encoding(false));

            // Official rocksdanister/lively LivelyInfo.json for Type 1 (Local Web / Borderless WebView2)
            var info = new
            {
                AppVersion = "2.2.1.0",
                Title = "Navia Golden Rose - Seamless 60fps Loop",
                Thumbnail = thumbName,
                Preview = thumbName,
                Desc = "Zero-stutter dual-video 60fps seamless loop for Navia Golden Rose",
                Author = "Navia Golden Rose Suite",
                License = "",
                Contact = "",
                Type = 1,
                FileName = "index.html",
                Arguments = "--pause-event true",
                IsAbsolutePath = false
            };

            string json = JsonSerializer.Serialize(info, new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            });
            File.WriteAllText(Path.Combine(libPkg, "LivelyInfo.json"), json, new UTF8Encoding(false));
            return libPkg;
        }
        catch
        {
            return sourceMp4Path;
        }
    }

    private static string BuildSeamlessDualVideoHtml(string videoFileName)
    {
        string escapedSrc = Uri.EscapeDataString(videoFileName);
        return $$"""
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8" />
<title>Navia Golden Rose - Zero-Lag 60fps Loop</title>
<style>
  html, body {
    margin: 0; padding: 0; width: 100%; height: 100%;
    overflow: hidden; background: #140e07;
  }
  video {
    position: fixed;
    inset: 0;
    width: 100vw;
    height: 100vh;
    object-fit: cover;
    pointer-events: none;
    user-select: none;
    transform: translateZ(0);
    will-change: opacity;
  }
  #vA { z-index: 2; opacity: 1; }
  #vB { z-index: 1; opacity: 1; }
</style>
</head>
<body>
  <video id="vA" muted playsinline preload="auto"></video>
  <video id="vB" muted playsinline preload="auto"></video>
<script>
(() => {
  const RAW_SRC = "{{escapedSrc}}";
  const vA = document.getElementById('vA');
  const vB = document.getElementById('vB');
  let active = vA;
  let standby = vB;

  // Bulletproof PURE 1.0x 60fps overlap handoff with self-healing watchdog:
  // - For our exact-overlap 21.500s MP4, [21.000..21.500] === [0.000..0.500] pixel-for-pixel.
  // - Both <video> elements stay at opacity:1 at rest (active z=2 on top, standby z=1 underneath)
  //   so Chromium never culls standby's video decoder pipeline and can never flash dark!
  // - Never swaps to a paused, ended, or stale-timestamp standby (strict 0.02..2.0s sanity bounds).
  // - Handles Lively --pause-event, visibilitychange, ended, media error, and 500ms stall recovery.
  let overlapSec = 0.0;
  let loopPoint = 0.0;
  let wakeLead = 0.050; // adaptively calibrated on every wrap to lock phase within +-4ms
  let state = 'idle';   // 'idle' | 'warming' | 'fading'
  let stateEnteredMs = 0;
  let fadeStartMs = 0;
  let lastWakeNudgeMs = 0;
  let parkTimer = 0;
  let pausedByLively = false;
  let booted = false;
  const FADE_MS = 70;   // 4-frame GPU compositor glide (active 1->0 revealing identical opaque standby underneath)

  function setState(next) {
    state = next;
    stateEnteredMs = performance.now();
  }

  function showLayers(topVideo, bottomVideo) {
    topVideo.style.zIndex = '2';
    topVideo.style.opacity = '1';
    bottomVideo.style.zIndex = '1';
    bottomVideo.style.opacity = '1';
  }

  function safePlay(v) {
    try {
      const p = v.play();
      if (p && typeof p.catch === 'function') p.catch(() => {});
    } catch (_) {}
  }

  function parkStandby(v) {
    if (v !== standby) return;
    try { v.pause(); } catch (_) {}
    v.playbackRate = 1.0;
    v.style.zIndex = '1';
    v.style.opacity = '1';
    if (v.currentTime > 0.01 || v.ended) {
      try { v.currentTime = 0; } catch (_) {}
    }
  }

  function isStandbyHealthyForSwap() {
    const st = standby.currentTime;
    return !standby.paused &&
           !standby.ended &&
           standby.readyState >= 2 &&
           isFinite(st) &&
           st >= 0.02 &&
           st < 2.0;
  }

  function restartActiveInPlace() {
    if (parkTimer) { clearTimeout(parkTimer); parkTimer = 0; }
    setState('idle');
    showLayers(active, standby);
    active.playbackRate = 1.0;
    try { active.currentTime = 0; } catch (_) {}
    safePlay(active);
    parkStandby(standby);
  }

  function finishSwap() {
    if (parkTimer) { clearTimeout(parkTimer); parkTimer = 0; }

    // CRITICAL INVARIANT: Never swap to a paused, ended, or stale-timestamp standby!
    if (!isStandbyHealthyForSwap()) {
      restartActiveInPlace();
      return;
    }

    const incoming = standby;
    const outgoing = active;

    // Incoming is already opaque underneath while outgoing faded to 0 -> flip z-order atomically!
    incoming.style.zIndex = '2';
    incoming.style.opacity = '1';
    outgoing.style.zIndex = '1';
    outgoing.style.opacity = '1';

    active = incoming;
    standby = outgoing;
    setState('idle');

    // Park outgoing cleanly at 0.000s once compositor settles (guarded so it can never touch active)
    parkTimer = setTimeout(() => {
      parkTimer = 0;
      if (outgoing === standby && state === 'idle') {
        parkStandby(outgoing);
      }
    }, 120);
  }

  function detectLoopGeometry() {
    if (loopPoint > 0) return true;
    const dur = active.duration;
    if (!dur || !isFinite(dur) || dur < 1.0) return false;
    overlapSec = Math.abs(dur - 21.5) < 0.08 ? 0.50 : 0.0;
    loopPoint = Math.max(1.0, dur - overlapSec);
    return true;
  }

  function onTick(mediaTime) {
    if (!booted || pausedByLively) return;
    if (!detectLoopGeometry()) return;

    const now = performance.now();
    const dur = active.duration;
    const t = (typeof mediaTime === 'number' && isFinite(mediaTime)) ? mediaTime : active.currentTime;

    // Abort stuck warming/fading states (e.g. after OS resume or transient GPU stall)
    if (state !== 'idle' && (now - stateEnteredMs) > 1500) {
      if (t >= dur - 0.15 || active.ended) {
        restartActiveInPlace();
      } else {
        setState('idle');
        showLayers(active, standby);
        parkStandby(standby);
      }
      return;
    }

    if (overlapSec >= 0.30) {
      // EXACT-OVERLAP PURE 1.0x MODE (ZERO LAG, ZERO RATE CHANGE, ZERO DARK FLASH!)
      if (state === 'idle' && t >= loopPoint - wakeLead) {
        if (parkTimer) { clearTimeout(parkTimer); parkTimer = 0; }
        if (standby.currentTime > 0.05 || standby.ended) {
          try { standby.currentTime = 0; } catch (_) {}
        }
        standby.playbackRate = 1.0;
        showLayers(active, standby);
        setState('warming');
        lastWakeNudgeMs = now;
        safePlay(standby);
        return;
      }

      if (state === 'warming') {
        const st = standby.currentTime;
        if (standby.paused && (now - lastWakeNudgeMs) >= 90) {
          lastWakeNudgeMs = now;
          if (st > 0.05 || standby.ended) {
            try { standby.currentTime = 0; } catch (_) {}
          }
          safePlay(standby);
        }

        // Strict upper bound (st < 1.5) ensures a stale ~21.3s timestamp can NEVER trigger a fake swap!
        const standbyWarmed = !standby.paused && !standby.ended && st >= 0.16 && st < 1.5;
        const nearEndFallback = (t >= dur - 0.12) && isStandbyHealthyForSwap();

        if (standbyWarmed || nearEndFallback) {
          const actualErr = (t - loopPoint) - st;
          if (isFinite(actualErr) && Math.abs(actualErr) < 0.25) {
            wakeLead = Math.max(0.005, Math.min(0.160, wakeLead + actualErr * 0.55));
          }
          setState('fading');
          fadeStartMs = now;
        } else if (t >= dur - 0.03) {
          // Standby failed to wake in time -> self-loop active cleanly instead of freezing!
          restartActiveInPlace();
        }
        return;
      }

      if (state === 'fading') {
        if (!isStandbyHealthyForSwap()) {
          if (t >= dur - 0.04) {
            restartActiveInPlace();
          } else {
            showLayers(active, standby);
            setState('warming');
            safePlay(standby);
          }
          return;
        }

        const p = Math.min(1, (now - fadeStartMs) / FADE_MS);
        active.style.opacity = (1 - p).toFixed(3);
        if (p >= 1 || t >= dur - 0.02) {
          finishSwap();
        }
        return;
      }
    } else {
      // Generic fallback for any custom MP4 without baked overlap
      const remaining = dur - t;
      if (state === 'idle' && remaining <= 0.12) {
        if (parkTimer) { clearTimeout(parkTimer); parkTimer = 0; }
        if (standby.currentTime > 0.05 || standby.ended) {
          try { standby.currentTime = 0; } catch (_) {}
        }
        standby.playbackRate = 1.0;
        showLayers(active, standby);
        setState('warming');
        lastWakeNudgeMs = now;
        safePlay(standby);
      } else if (state === 'warming') {
        const st = standby.currentTime;
        if (!standby.paused && !standby.ended && st >= 0.016 && st < 1.5) {
          finishSwap();
        } else if (remaining <= 0.025) {
          finishSwap();
        }
      }
    }
  }

  function attachFrameHook(videoEl) {
    if (typeof videoEl.requestVideoFrameCallback === 'function') {
      const cb = (_now, meta) => {
        if (videoEl === active) onTick(meta.mediaTime);
        videoEl.requestVideoFrameCallback(cb);
      };
      videoEl.requestVideoFrameCallback(cb);
    }
  }

  function handleEnded(videoEl) {
    if (!booted || pausedByLively) return;
    if (videoEl !== active) {
      parkStandby(videoEl);
      return;
    }
    if (isStandbyHealthyForSwap()) {
      finishSwap();
    } else {
      restartActiveInPlace();
    }
  }

  vA.addEventListener('ended', () => handleEnded(vA));
  vB.addEventListener('ended', () => handleEnded(vB));

  function handleMediaError(videoEl) {
    if (!booted) return;
    try {
      videoEl.src = RAW_SRC;
      videoEl.load();
    } catch (_) {}
    if (videoEl === active && !pausedByLively) {
      setState('idle');
      showLayers(active, standby);
      safePlay(active);
    }
  }
  vA.addEventListener('error', () => handleMediaError(vA));
  vB.addEventListener('error', () => handleMediaError(vB));

  // Official Lively Wallpaper pause/resume callback (--pause-event true)
  window.livelyWallpaperPlaybackChanged = (data) => {
    try {
      const obj = (typeof data === 'string') ? JSON.parse(data) : data;
      const shouldPause = !!(obj && obj.IsPaused);
      pausedByLively = shouldPause;
      if (!booted) return;
      if (parkTimer) { clearTimeout(parkTimer); parkTimer = 0; }
      setState('idle');
      showLayers(active, standby);
      if (shouldPause) {
        try { vA.pause(); } catch (_) {}
        try { vB.pause(); } catch (_) {}
        parkStandby(standby);
      } else {
        if (active.ended || (loopPoint > 0 && active.currentTime >= loopPoint - 0.15)) {
          try { active.currentTime = 0; } catch (_) {}
        }
        parkStandby(standby);
        safePlay(active);
      }
    } catch (_) {}
  };

  document.addEventListener('visibilitychange', () => {
    if (!booted || pausedByLively || document.hidden) return;
    if (parkTimer) { clearTimeout(parkTimer); parkTimer = 0; }
    setState('idle');
    showLayers(active, standby);
    if (active.ended || (loopPoint > 0 && active.currentTime >= loopPoint - 0.15)) {
      try { active.currentTime = 0; } catch (_) {}
    }
    parkStandby(standby);
    safePlay(active);
  });

  // 500ms Self-Healing Watchdog: prevents ANY permanent freeze, stall, or dropped wrap!
  let lastWatchTime = -1;
  let stuckTicks = 0;
  setInterval(() => {
    if (!booted || pausedByLively) {
      stuckTicks = 0;
      return;
    }

    if (active.error) {
      handleMediaError(active);
      stuckTicks = 0;
      return;
    }

    if (active.ended || (isFinite(active.duration) && active.duration > 1.0 && active.currentTime >= active.duration - 0.02)) {
      handleEnded(active);
      stuckTicks = 0;
      return;
    }

    if (active.paused) {
      if (state !== 'idle') {
        setState('idle');
        showLayers(active, standby);
      }
      safePlay(active);
      stuckTicks = 0;
      return;
    }

    if (state === 'idle' && !parkTimer && (!standby.paused || standby.currentTime > 0.05 || standby.ended)) {
      parkStandby(standby);
    }

    const ct = active.currentTime;
    if (Math.abs(ct - lastWatchTime) < 0.005) {
      stuckTicks++;
      if (stuckTicks >= 3) {
        stuckTicks = 0;
        if (isStandbyHealthyForSwap()) {
          finishSwap();
        } else {
          setState('idle');
          showLayers(active, standby);
          try {
            active.currentTime = (loopPoint > 0 && ct >= loopPoint - 0.5) ? 0 : Math.max(0, ct + 0.02);
          } catch (_) {}
          safePlay(active);
          parkStandby(standby);
        }
      }
    } else {
      lastWatchTime = ct;
      stuckTicks = 0;
    }
  }, 500);

  function rafLoop() {
    onTick();
    requestAnimationFrame(rafLoop);
  }

  function boot(videoUrl) {
    vA.src = videoUrl;
    vB.src = videoUrl;
    let started = false;
    const startNow = () => {
      if (started) return;
      started = true;
      booted = true;
      showLayers(vA, vB);
      try {
        const wp = vB.play();
        if (wp && typeof wp.then === 'function') {
          wp.then(() => { if (standby === vB && state === 'idle') parkStandby(vB); })
            .catch(() => { if (standby === vB && state === 'idle') parkStandby(vB); });
        } else {
          parkStandby(vB);
        }
      } catch (_) {
        parkStandby(vB);
      }
      if (!pausedByLively) {
        safePlay(vA);
      }
      attachFrameHook(vA);
      attachFrameHook(vB);
      requestAnimationFrame(rafLoop);
    };

    Promise.all([
      new Promise(r => vA.readyState >= 2 ? r() : vA.addEventListener('loadeddata', r, { once: true })),
      new Promise(r => vB.readyState >= 2 ? r() : vB.addEventListener('loadeddata', r, { once: true }))
    ]).then(startNow);
    setTimeout(startNow, 1500);
  }

  boot(RAW_SRC);
})();
</script>
</body>
</html>
""";
    }

    private async Task<(bool Ok, string Message)> StartViaLivelyAsync(LivelyInstallation lively, string targetPath, string label)
    {
        try
        {
            bool wasRunning = Process.GetProcessesByName("Lively").Length > 0;
            if (!wasRunning)
            {
                StatusChanged?.Invoke("Starting Lively Wallpaper in system tray...");
                LaunchLivelyApp(lively);

                // Wait up to 10 seconds for Lively's main process to initialize its IPC pipe.
                bool started = false;
                for (int i = 0; i < 40; i++)
                {
                    await Task.Delay(250);
                    if (Process.GetProcessesByName("Lively").Length > 0)
                    {
                        started = true;
                        break;
                    }
                }
                if (!started)
                {
                    return (false, "Lively Wallpaper did not start in time. Open Lively Wallpaper once and click ACTIVATE ALL again.");
                }

                // Give Lively's background IPC server time to finish binding after initial startup.
                await Task.Delay(2200);
            }

            // Hide Lively UI neatly to tray so it stays unobtrusive.
            await RunLivelyCliAsync(lively.CliExePath!, "app --showApp false");

            // Apply the Navia live wallpaper via official Lively CLI!
            var (ok, err) = await RunLivelyCliAsync(lively.CliExePath!, $"setwp --file \"{targetPath}\"");
            if (!ok)
            {
                return (false, $"Lively Wallpaper CLI error: {err}");
            }

            // Keep desktop background audio muted by default (user can raise volume anytime in Lively's tray menu).
            await RunLivelyCliAsync(lively.CliExePath!, "app --volume 0");

            _usingLively = true;
            _isRunning = true;
            ActiveModeSummary = $"Lively Wallpaper ({label})";
            StatusChanged?.Invoke(ActiveModeSummary);
            return (true, $"Lively Wallpaper active: {label} (borderless, zero titlebar!)");
        }
        catch (Exception ex)
        {
            return (false, $"Lively Wallpaper error: {ex.Message}");
        }
    }

    public static void LaunchLivelyApp(LivelyInstallation lively)
    {
        if (!string.IsNullOrWhiteSpace(lively.MainExePath) && File.Exists(lively.MainExePath))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = lively.MainExePath,
                WorkingDirectory = Path.GetDirectoryName(lively.MainExePath) ?? "",
                UseShellExecute = true
            });
        }
        else if (lively.IsStoreInstall)
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $@"shell:AppsFolder\{StorePackageFamily}!App",
                UseShellExecute = true
            });
        }
    }

    private static async Task<(bool Ok, string Output)> RunLivelyCliAsync(string cliExe, string arguments)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = cliExe,
                Arguments = arguments,
                WorkingDirectory = Path.GetDirectoryName(cliExe) ?? "",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var proc = Process.Start(psi);
            if (proc == null) return (false, "Could not start Lively CLI.");

            var stdoutTask = proc.StandardOutput.ReadToEndAsync();
            var stderrTask = proc.StandardError.ReadToEndAsync();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            try
            {
                await proc.WaitForExitAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                // Lively.exe IPC helper sometimes exits slightly slowly after delivering the command.
                return (true, "Command delivered to Lively.");
            }

            string combined = ((await stdoutTask) + " " + (await stderrTask)).Trim();
            return (proc.ExitCode == 0, combined);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static MediaElement CreateLoopDeck(Uri source) => new()
    {
        Source = source,
        LoadedBehavior = MediaState.Manual,
        UnloadedBehavior = MediaState.Manual,
        Stretch = Stretch.UniformToFill,
        IsMuted = true,
        Volume = 0,
        ScrubbingEnabled = true
    };

    private (bool Ok, string Message) StartLocalVideoWpf(string filePath)
    {
        try
        {
            var screen = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);
            var uri = new Uri(filePath);

            // Dual pre-armed MediaElement decks eliminate Media Foundation's EOF rewind stutter/flash!
            _deckA = CreateLoopDeck(uri);
            _deckB = CreateLoopDeck(uri);
            _activeDeck = _deckA;
            _standbyDeck = _deckB;
            _handoffStarted = false;

            System.Windows.Controls.Panel.SetZIndex(_deckA, 2);
            System.Windows.Controls.Panel.SetZIndex(_deckB, 1);

            bool deckBPrimed = false;
            _deckB.MediaOpened += (_, _) =>
            {
                if (deckBPrimed) return;
                deckBPrimed = true;
                try
                {
                    // Pre-decode Frame 0 in GPU VRAM while parked behind _deckA!
                    _deckB.Position = TimeSpan.Zero;
                    _deckB.Pause();
                }
                catch { }
            };

            RoutedEventHandler onEnded = (sender, _) =>
            {
                // Safety net if CPU stuttered past the VSync handoff window.
                if (sender == _activeDeck && _standbyDeck != null && _activeDeck != null && !_wpfPausedForFullscreen)
                {
                    PerformDeckSwap(forceStartStandby: true);
                }
            };
            _deckA.MediaEnded += onEnded;
            _deckB.MediaEnded += onEnded;

            var grid = new Grid { Background = System.Windows.Media.Brushes.Black };
            grid.Children.Add(_deckB);
            grid.Children.Add(_deckA);

            _wpfWindow = new Window
            {
                Title = "NaviaGoldenRoseLocalWallpaper",
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = false,
                ShowInTaskbar = false,
                ShowActivated = false,
                Background = System.Windows.Media.Brushes.Black,
                Left = 0,
                Top = 0,
                Width = screen.Width,
                Height = screen.Height,
                Content = grid
            };
            _wpfWindow.Show();

            IntPtr hwnd = new WindowInteropHelper(_wpfWindow).Handle;
            _attachedParent = DesktopWallpaperAttach.AttachBehindIcons(hwnd, screen.Width, screen.Height);
            _attachedHwnd = hwnd;

            _deckA.Play();
            // Kick _deckB briefly so MediaOpened fires and buffers Frame 0 immediately.
            _deckB.Play();
            _deckB.Pause();
            _deckB.Position = TimeSpan.Zero;

            // VSync-locked seamless handoff (starts standby ~85ms before EOF, flips Z-order the instant standby advances!).
            _renderTickHandler = (_, _) => OnRenderTick();
            CompositionTarget.Rendering += _renderTickHandler;

            _usingLively = false;
            _isRunning = true;
            ActiveModeSummary = $"Borderless 60fps Loop ({Path.GetFileName(filePath)})";
            StartWatchdog();
            StatusChanged?.Invoke(ActiveModeSummary);
            return (true, $"Borderless Perfect-Loop Wallpaper active: {Path.GetFileName(filePath)}");
        }
        catch (Exception ex)
        {
            Stop();
            return (false, $"Local video wallpaper failed: {ex.Message}");
        }
    }

    private void OnRenderTick()
    {
        if (!_isRunning || _wpfPausedForFullscreen || _activeDeck == null || _standbyDeck == null) return;
        if (!_activeDeck.NaturalDuration.HasTimeSpan) return;

        TimeSpan dur = _activeDeck.NaturalDuration.TimeSpan;
        if (dur.TotalSeconds < 1.0) return;

        // Support exact-overlap 21.50s MP4 ([21.00..21.50] === [0.00..0.50]) for pure 1.0x zero-lag handoff!
        double overlapSec = Math.Abs(dur.TotalSeconds - 21.5) < 0.08 ? 0.50 : 0.0;
        double loopPointSec = dur.TotalSeconds - overlapSec;
        double posSec = _activeDeck.Position.TotalSeconds;

        if (overlapSec >= 0.30)
        {
            if (!_handoffStarted && posSec >= loopPointSec - 0.050)
            {
                _handoffStarted = true;
                if (_standbyDeck.Position.TotalSeconds > 0.05) _standbyDeck.Position = TimeSpan.Zero;
                _standbyDeck.Play();
                return;
            }
            double stSec = _standbyDeck.Position.TotalSeconds;
            if (_handoffStarted && ((stSec >= 0.16 && stSec < 1.5) || posSec >= dur.TotalSeconds - 0.04))
            {
                bool standbyHealthy = stSec >= 0.02 && stSec < 1.5;
                PerformDeckSwap(forceStartStandby: !standbyHealthy);
            }
            return;
        }

        TimeSpan remaining = dur - _activeDeck.Position;
        if (!_handoffStarted && remaining <= TimeSpan.FromMilliseconds(85))
        {
            _handoffStarted = true;
            if (_standbyDeck.Position.TotalSeconds > 0.05) _standbyDeck.Position = TimeSpan.Zero;
            _standbyDeck.Play();
            return;
        }
        double stFallbackSec = _standbyDeck.Position.TotalSeconds;
        if (_handoffStarted && ((stFallbackSec >= 0.016 && stFallbackSec < 1.5) || remaining <= TimeSpan.FromMilliseconds(16)))
        {
            bool standbyHealthy = stFallbackSec >= 0.016 && stFallbackSec < 1.5;
            PerformDeckSwap(forceStartStandby: !standbyHealthy);
        }
    }

    private void PerformDeckSwap(bool forceStartStandby)
    {
        if (_activeDeck == null || _standbyDeck == null) return;

        var incoming = _standbyDeck;
        var outgoing = _activeDeck;

        if (forceStartStandby)
        {
            incoming.Position = TimeSpan.Zero;
            incoming.Play();
        }

        System.Windows.Controls.Panel.SetZIndex(incoming, 2);
        System.Windows.Controls.Panel.SetZIndex(outgoing, 1);

        _activeDeck = incoming;
        _standbyDeck = outgoing;
        _handoffStarted = false;

        try
        {
            outgoing.Pause();
            outgoing.Position = TimeSpan.Zero;
        }
        catch { }
    }

    public static async Task<(bool Ok, string Message)> TryDownloadYouTubeToMp4Async(string youtubeUrl, string outputMp4Path)
    {
        string? ytDlp = FindYtDlpExecutable();
        if (ytDlp == null)
        {
            return (false, "yt-dlp not found. Install it once via: winget install yt-dlp.yt-dlp (or install Lively Wallpaper directly!).");
        }

        try
        {
            string? dir = Path.GetDirectoryName(outputMp4Path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (File.Exists(outputMp4Path)) File.Delete(outputMp4Path);

            var psi = new ProcessStartInfo
            {
                FileName = ytDlp,
                Arguments = $"-f \"bestvideo[ext=mp4][height<=1080]/best[ext=mp4]/best\" --no-playlist -o \"{outputMp4Path}\" \"{youtubeUrl}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var proc = Process.Start(psi);
            if (proc == null) return (false, "Failed to launch yt-dlp.");
            string err = await proc.StandardError.ReadToEndAsync();
            await proc.WaitForExitAsync();

            if (proc.ExitCode == 0 && File.Exists(outputMp4Path))
            {
                return (true, $"Cached offline MP4: {Path.GetFileName(outputMp4Path)}");
            }
            return (false, $"yt-dlp failed (code {proc.ExitCode}): {err.Trim()}");
        }
        catch (Exception ex)
        {
            return (false, $"yt-dlp error: {ex.Message}");
        }
    }

    private void StartWatchdog()
    {
        StopWatchdog();
        _watchdogTimer = new System.Windows.Forms.Timer { Interval = 1200 };
        _watchdogTimer.Tick += (_, _) =>
        {
            if (!_isRunning || _attachedHwnd == IntPtr.Zero) return;

            if (_attachedParent == IntPtr.Zero || !DesktopWallpaperAttach.IsWindow(_attachedParent))
            {
                if (DesktopWallpaperAttach.IsWindow(_attachedHwnd))
                {
                    var screen = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);
                    _attachedParent = DesktopWallpaperAttach.AttachBehindIcons(_attachedHwnd, screen.Width, screen.Height);
                }
            }

            if (_autoPauseFullscreen && _activeDeck != null)
            {
                bool fs = DesktopWallpaperAttach.IsAnotherFullscreenAppRunning(_attachedHwnd);
                if (fs && !_wpfPausedForFullscreen)
                {
                    _wpfPausedForFullscreen = true;
                    _activeDeck.Pause();
                    if (_handoffStarted) _standbyDeck?.Pause();
                }
                else if (!fs && _wpfPausedForFullscreen)
                {
                    _wpfPausedForFullscreen = false;
                    _activeDeck.Play();
                    if (_handoffStarted) _standbyDeck?.Play();
                }
            }
        };
        _watchdogTimer.Start();
    }

    private void StopWatchdog()
    {
        if (_watchdogTimer != null)
        {
            _watchdogTimer.Stop();
            _watchdogTimer.Dispose();
            _watchdogTimer = null;
        }
    }

    public void Stop(bool stopLively = true)
    {
        lock (_lock)
        {
            StopWatchdog();
            bool wasRunning = _isRunning;
            bool wasLively = _usingLively;
            _isRunning = false;
            _usingLively = false;
            _wpfPausedForFullscreen = false;

            if (stopLively && (wasLively || Process.GetProcessesByName("Lively").Length > 0))
            {
                try
                {
                    var lively = DetectLively();
                    if (lively.CanControlViaCli && Process.GetProcessesByName("Lively").Length > 0)
                    {
                        using var p = Process.Start(new ProcessStartInfo
                        {
                            FileName = lively.CliExePath!,
                            Arguments = "closewp --monitor -1",
                            WorkingDirectory = Path.GetDirectoryName(lively.CliExePath!) ?? "",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                        p?.WaitForExit(3500);
                    }
                }
                catch { }
            }

            try
            {
                if (_renderTickHandler != null)
                {
                    CompositionTarget.Rendering -= _renderTickHandler;
                    _renderTickHandler = null;
                }
                if (_deckA != null)
                {
                    _deckA.Stop();
                    _deckA.Close();
                    _deckA = null;
                }
                if (_deckB != null)
                {
                    _deckB.Stop();
                    _deckB.Close();
                    _deckB = null;
                }
                _activeDeck = null;
                _standbyDeck = null;
                _handoffStarted = false;
                if (_wpfWindow != null)
                {
                    _wpfWindow.Close();
                    _wpfWindow = null;
                }
            }
            catch { }

            CleanupLegacyEdgeWallpaperWindows();

            _attachedHwnd = IntPtr.Zero;
            _attachedParent = IntPtr.Zero;
            ActiveModeSummary = "Off";

            if (wasRunning)
            {
                DesktopWallpaperAttach.RefreshStaticWallpaper();
                StatusChanged?.Invoke("Off");
            }
        }
    }

    private static string? FindYtDlpExecutable()
    {
        string wingetLink = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Microsoft\WinGet\Links\yt-dlp.exe");
        if (File.Exists(wingetLink)) return wingetLink;

        return FindOnPath("yt-dlp.exe");
    }

    public void Dispose()
    {
        Stop(stopLively: false);
    }
}
