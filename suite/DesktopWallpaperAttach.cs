using System;
using System.Runtime.InteropServices;
using System.Text;

namespace NaviaGoldenRoseSuite;

/// <summary>
/// Attaches a borderless live wallpaper window cleanly BEHIND Windows desktop icons on BOTH:
///   - Windows 11 24H2 / 25H2 ("Raised Desktop" where Progman has WS_EX_NOREDIRECTIONBITMAP and
///     SHELLDLL_DefView + WorkerW are direct children of Progman), AND
///   - Windows 10 / Windows 11 22H2-23H2 (classic top-level WorkerW sibling behind SHELLDLL_DefView).
/// </summary>
public static class DesktopWallpaperAttach
{
    public const int GWL_STYLE = -16;
    public const int GWL_EXSTYLE = -20;

    public const uint WS_CHILD = 0x40000000;
    public const uint WS_VISIBLE = 0x10000000;
    public const uint WS_CAPTION = 0x00C00000;
    public const uint WS_THICKFRAME = 0x00040000;
    public const uint WS_MINIMIZEBOX = 0x00020000;
    public const uint WS_MAXIMIZEBOX = 0x00010000;
    public const uint WS_SYSMENU = 0x00080000;
    public const uint WS_POPUP = 0x80000000;

    public const uint WS_EX_LAYERED = 0x00080000;
    public const uint WS_EX_TRANSPARENT = 0x00000020;
    public const uint WS_EX_TOOLWINDOW = 0x00000080;
    public const uint WS_EX_NOACTIVATE = 0x08000000;
    public const uint WS_EX_APPWINDOW = 0x00040000;
    public const uint WS_EX_NOREDIRECTIONBITMAP = 0x00200000;

    public const uint LWA_ALPHA = 0x02;
    public const uint SMTO_NORMAL = 0x0000;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_SHOWWINDOW = 0x0040;
    public const uint SWP_FRAMECHANGED = 0x0020;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOZORDER = 0x0004;

    public const uint SPI_SETDESKWALLPAPER = 0x0014;
    public const uint SPI_GETDESKWALLPAPER = 0x0073;
    public const uint SPI_SETCURSORS = 0x0057;
    public const uint SPIF_SENDCHANGE = 0x02;

    public const uint WM_CLOSE = 0x0010;
    public const uint WM_SETTINGCHANGE = 0x001A;
    public static readonly IntPtr HWND_BROADCAST = new(0xFFFF);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindowEx(IntPtr parentHandle, IntPtr childAfter, string? lclassName, string? windowTitle);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SendMessageTimeout(
        IntPtr hWnd, uint Msg, UIntPtr wParam, IntPtr lParam,
        uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern IntPtr SendMessageTimeout(
        IntPtr hWnd, uint Msg, UIntPtr wParam, string lParam,
        uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    public static long GetWindowLong(IntPtr hWnd, int nIndex) => GetWindowLongPtr64(hWnd, nIndex).ToInt64();
    public static IntPtr SetWindowLong(IntPtr hWnd, int nIndex, long value) => SetWindowLongPtr64(hWnd, nIndex, new IntPtr(value));

    [DllImport("user32.dll")]
    public static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, StringBuilder pvParam, uint fWinIni);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, string? pvParam, uint fWinIni);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

    public sealed record DesktopLayerInfo(
        IntPtr Progman,
        IntPtr ShellDefView,
        IntPtr WorkerW,
        bool IsRaisedDesktop24H2);

    public static DesktopLayerInfo DiscoverDesktopLayer(bool spawnWorkerW = true)
    {
        IntPtr progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero)
        {
            return new DesktopLayerInfo(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, false);
        }

        if (spawnWorkerW)
        {
            // Standard undocumented Progman message used by Lively Wallpaper & Wallpaper Engine to split desktop WorkerW.
            SendMessageTimeout(progman, 0x052C, new UIntPtr(0xD), new IntPtr(0x1), SMTO_NORMAL, 1000, out _);
        }

        long exStyle = GetWindowLong(progman, GWL_EXSTYLE);
        bool isRaised24H2 = (exStyle & WS_EX_NOREDIRECTIONBITMAP) != 0;

        IntPtr shellDefView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        IntPtr workerW = IntPtr.Zero;

        if (shellDefView != IntPtr.Zero)
        {
            // Windows 11 24H2 / 25H2: SHELLDLL_DefView & WorkerW are direct children of Progman.
            workerW = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
        }
        else
        {
            // Windows 10 / Windows 11 22H2-23H2: SHELLDLL_DefView moved under a top-level WorkerW,
            // and the wallpaper WorkerW is the next top-level WorkerW sibling!
            EnumWindows((topHwnd, _) =>
            {
                IntPtr def = FindWindowEx(topHwnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (def != IntPtr.Zero)
                {
                    shellDefView = def;
                    workerW = FindWindowEx(IntPtr.Zero, topHwnd, "WorkerW", null);
                    return false;
                }
                return true;
            }, IntPtr.Zero);
        }

        return new DesktopLayerInfo(progman, shellDefView, workerW, isRaised24H2);
    }

    /// <summary>
    /// Parents <paramref name="wallpaperHwnd"/> cleanly behind desktop icons, sized across the primary monitor.
    /// Returns the actual parent HWND so a watchdog can detect Explorer restarts.
    /// </summary>
    public static IntPtr AttachBehindIcons(IntPtr wallpaperHwnd, int width, int height)
    {
        var layer = DiscoverDesktopLayer(spawnWorkerW: true);
        if (layer.Progman == IntPtr.Zero) return IntPtr.Zero;

        // Strip window chrome (titlebar, resize borders) and prepare as click-through child window.
        long style = GetWindowLong(wallpaperHwnd, GWL_STYLE);
        style &= ~(long)(WS_CAPTION | WS_THICKFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_SYSMENU | WS_POPUP);
        style |= (long)(WS_CHILD | WS_VISIBLE);
        SetWindowLong(wallpaperHwnd, GWL_STYLE, style);

        long exStyle = GetWindowLong(wallpaperHwnd, GWL_EXSTYLE);
        exStyle &= ~(long)WS_EX_APPWINDOW;
        exStyle |= (long)(WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        SetWindowLong(wallpaperHwnd, GWL_EXSTYLE, exStyle);
        SetLayeredWindowAttributes(wallpaperHwnd, 0, 255, LWA_ALPHA);

        if (layer.IsRaisedDesktop24H2 && layer.ShellDefView != IntPtr.Zero)
        {
            // Windows 11 24H2 / 25H2 Raised Desktop:
            // Child of Progman placed strictly BELOW SHELLDLL_DefView (icons) and ABOVE background WorkerW!
            SetParent(wallpaperHwnd, layer.Progman);
            SetWindowPos(wallpaperHwnd, layer.ShellDefView, 0, 0, width, height,
                SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_FRAMECHANGED);
            return layer.Progman;
        }

        IntPtr targetParent = layer.WorkerW != IntPtr.Zero ? layer.WorkerW : layer.Progman;
        SetParent(wallpaperHwnd, targetParent);
        SetWindowPos(wallpaperHwnd, IntPtr.Zero, 0, 0, width, height,
            SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_FRAMECHANGED | SWP_NOZORDER);
        return targetParent;
    }

    public static void RefreshStaticWallpaper()
    {
        try
        {
            var sb = new StringBuilder(1024);
            if (SystemParametersInfo(SPI_GETDESKWALLPAPER, (uint)sb.Capacity, sb, 0))
            {
                string wp = sb.ToString();
                if (!string.IsNullOrWhiteSpace(wp))
                {
                    SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, wp, SPIF_SENDCHANGE);
                }
            }
        }
        catch { }
    }

    public static bool IsAnotherFullscreenAppRunning(IntPtr ignoreHwnd)
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == ignoreHwnd) return false;
        if (!IsWindowVisible(fg)) return false;

        var cls = new StringBuilder(64);
        GetClassName(fg, cls, cls.Capacity);
        string c = cls.ToString();
        if (c is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Windows.UI.Core.CoreWindow")
            return false;

        if (!GetWindowRect(fg, out var r)) return false;
        var screen = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);
        return (r.Right - r.Left) >= screen.Width - 2 && (r.Bottom - r.Top) >= screen.Height - 2;
    }

    public static void RestoreSystemCursorsForce()
    {
        SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, SPIF_SENDCHANGE);
    }
}
