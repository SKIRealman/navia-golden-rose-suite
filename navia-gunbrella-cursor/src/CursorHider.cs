using System;
using System.Runtime.InteropServices;

namespace NaviaGunbrellaCursor;

/// <summary>
/// Replaces standard OS cursors with a 100% transparent 32x32 blank cursor while the Navia
/// Gunbrella overlay (with its built-in yellow shine star tip) is active.
/// Always restores all default Windows cursors cleanly via SPI_SETCURSORS on pause, exit, or crash.
/// </summary>
public sealed class CursorHider : IDisposable
{
    private static readonly byte[] BlankAndMask = CreateFilled(128, 0xFF);
    private static readonly byte[] BlankXorMask = new byte[128];

    private bool _hidden;
    private static readonly object RestoreLock = new();

    public bool IsHidden => _hidden;

    public void SetHidden(bool hide)
    {
        if (hide == _hidden) return;
        if (hide) Hide();
        else Restore();
    }

    public void Hide()
    {
        lock (RestoreLock)
        {
            if (_hidden) return;

            bool anySet = false;
            foreach (uint id in NativeMethods.CursorIdsToHide)
            {
                // SetSystemCursor consumes the HCURSOR handle, so create a fresh blank handle per cursor ID.
                IntPtr hCur = CreateBlankCursor();
                if (hCur != IntPtr.Zero)
                {
                    if (NativeMethods.SetSystemCursor(hCur, id))
                    {
                        anySet = true;
                    }
                    else
                    {
                        NativeMethods.DestroyCursor(hCur);
                    }
                }
            }
            _hidden = anySet;
        }
    }

    public void Restore()
    {
        lock (RestoreLock)
        {
            if (!_hidden) return;
            RestoreSystemCursorsForce();
            _hidden = false;
        }
    }

    public static void RestoreSystemCursorsForce()
    {
        NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETCURSORS, 0, IntPtr.Zero, NativeMethods.SPIF_SENDCHANGE);
    }

    public static bool VerifyBlankCursorCreation(out string summary)
    {
        IntPtr hCur = CreateBlankCursor();
        if (hCur == IntPtr.Zero)
        {
            summary = $"CreateCursor failed (Win32 err={Marshal.GetLastWin32Error()})";
            return false;
        }
        try
        {
            bool ok = NativeMethods.GetIconInfo(hCur, out var info);
            if (info.hbmColor != IntPtr.Zero) NativeMethods.DeleteObject(info.hbmColor);
            if (info.hbmMask != IntPtr.Zero) NativeMethods.DeleteObject(info.hbmMask);
            summary = $"Blank HCURSOR OK | fIcon={info.fIcon} | hotspot=({info.xHotspot},{info.yHotspot})";
            return ok && !info.fIcon && info.xHotspot == 0 && info.yHotspot == 0;
        }
        finally
        {
            NativeMethods.DestroyCursor(hCur);
        }
    }

    private static IntPtr CreateBlankCursor()
    {
        return NativeMethods.CreateCursor(IntPtr.Zero, 0, 0, 32, 32, BlankAndMask, BlankXorMask);
    }

    private static byte[] CreateFilled(int len, byte value)
    {
        var arr = new byte[len];
        Array.Fill(arr, value);
        return arr;
    }

    public void Dispose()
    {
        Restore();
    }
}
