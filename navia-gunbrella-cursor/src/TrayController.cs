using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NaviaGunbrellaCursor;

public sealed class TrayController : ApplicationContext
{
    private const string RunRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "NaviaGunbrellaCursor";

    private readonly AppConfig _config;
    private readonly SpriteAssets _assets;
    private readonly CursorHider _cursorHider;
    private readonly OverlayForm _overlay;
    private readonly NotifyIcon _notifyIcon;
    private readonly Icon _trayIcon;

    private readonly ToolStripMenuItem _enabledItem;
    private readonly ToolStripMenuItem _hideCursorItem;
    private readonly ToolStripMenuItem _sparklesItem;
    private readonly ToolStripMenuItem _startupItem;
    private readonly ToolStripMenuItem[] _scaleItems;
    private readonly ToolStripMenuItem[] _feelItems;

    public TrayController(AppConfig config, SpriteAssets assets)
    {
        _config = config;
        _assets = assets;
        _cursorHider = new CursorHider();
        _overlay = new OverlayForm(assets, config, _cursorHider);
        _overlay.ToggleRequestedByHotkey += ToggleEnabled;
        _overlay.ExitRequestedByHotkey += ExitCleanly;

        _trayIcon = BuildTrayIcon();

        bool hasUiAccess = NativeMethods.HasUiAccessPrivilege();
        var menu = new ContextMenuStrip();

        var layerStatusItem = new ToolStripMenuItem(
            hasUiAccess
                ? "Layer: Above Taskbar & Start (UI Access Active)"
                : "Layer: Standard (Run Install Above Taskbar & Start.bat)")
        {
            Enabled = false
        };
        menu.Items.Add(layerStatusItem);
        menu.Items.Add(new ToolStripSeparator());

        _enabledItem = new ToolStripMenuItem("Active (Ctrl+Alt+Shift+N)", null, (_, _) => ToggleEnabled())
        {
            Checked = _config.Enabled
        };
        menu.Items.Add(_enabledItem);

        _hideCursorItem = new ToolStripMenuItem("Hide Default Windows Cursor", null, (_, _) =>
        {
            _config.HideSystemCursor = !_config.HideSystemCursor;
            _config.Save();
            SyncChecks();
            _overlay.ApplyConfig();
        });
        menu.Items.Add(_hideCursorItem);

        _sparklesItem = new ToolStripMenuItem("Ceremonial Crystalshot Click Blast", null, (_, _) =>
        {
            _config.ClickSparkles = !_config.ClickSparkles;
            _config.Save();
            SyncChecks();
        });
        menu.Items.Add(_sparklesItem);

        menu.Items.Add(new ToolStripSeparator());

        var sizeMenu = new ToolStripMenuItem("Size");
        (string Label, double Value)[] sizes =
        {
            ("Small (75%)", 0.75),
            ("Normal (100%)", 1.0),
            ("Large (135%)", 1.35),
            ("Huge (175%)", 1.75)
        };
        _scaleItems = new ToolStripMenuItem[sizes.Length];
        for (int i = 0; i < sizes.Length; i++)
        {
            double val = sizes[i].Value;
            var item = new ToolStripMenuItem(sizes[i].Label, null, (_, _) =>
            {
                _config.Scale = val;
                _config.Save();
                SyncChecks();
                _overlay.ApplyConfig();
            })
            {
                Tag = val
            };
            _scaleItems[i] = item;
            sizeMenu.DropDownItems.Add(item);
        }
        menu.Items.Add(sizeMenu);

        var feelMenu = new ToolStripMenuItem("Swing Physics");
        (string Label, SwingFeel Value)[] feels =
        {
            ("Soft", SwingFeel.Soft),
            ("Normal", SwingFeel.Normal),
            ("Wild!", SwingFeel.Wild)
        };
        _feelItems = new ToolStripMenuItem[feels.Length];
        for (int i = 0; i < feels.Length; i++)
        {
            SwingFeel feel = feels[i].Value;
            var item = new ToolStripMenuItem(feels[i].Label, null, (_, _) =>
            {
                _config.SwingFeel = feel;
                _config.Save();
                SyncChecks();
            })
            {
                Tag = feel
            };
            _feelItems[i] = item;
            feelMenu.DropDownItems.Add(item);
        }
        menu.Items.Add(feelMenu);

        menu.Items.Add(new ToolStripSeparator());

        _startupItem = new ToolStripMenuItem("Start with Windows", null, (_, _) => ToggleStartup());
        menu.Items.Add(_startupItem);

        menu.Items.Add(new ToolStripMenuItem("Restore Default Cursor Now", null, (_, _) =>
        {
            _config.HideSystemCursor = false;
            _config.Save();
            CursorHider.RestoreSystemCursorsForce();
            SyncChecks();
            _overlay.ApplyConfig();
        }));

        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(new ToolStripMenuItem("Exit (Ctrl+Alt+Shift+X)", null, (_, _) => ExitCleanly()));

        _notifyIcon = new NotifyIcon
        {
            Icon = _trayIcon,
            Text = "Navia Gunbrella Cursor (Right-click for menu / Exit)",
            ContextMenuStrip = menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => ToggleEnabled();

        SyncChecks();
        _overlay.StartOverlay();

        // Friendly brief startup tip so the user always knows where the tray icon, layer mode, & hotkeys are!
        string modeLine = hasUiAccess
            ? "UI Access active — Navia renders in front of Taskbar, Tab Previews & Start!"
            : "Tip: Run 'Install Above Taskbar & Start.bat' to render Navia above Taskbar tabs & Start.";
        _notifyIcon.ShowBalloonTip(
            4500,
            "Navia Gunbrella Cursor",
            $"{modeLine}\nRight-click the golden icon in ^ tray to customize or Exit (Ctrl+Alt+Shift+X).",
            ToolTipIcon.Info);
    }

    private void ToggleEnabled()
    {
        _config.Enabled = !_config.Enabled;
        _config.Save();
        SyncChecks();
        _overlay.ApplyConfig();
    }

    private void SyncChecks()
    {
        _enabledItem.Checked = _config.Enabled;
        _hideCursorItem.Checked = _config.HideSystemCursor;
        _sparklesItem.Checked = _config.ClickSparkles;
        _startupItem.Checked = IsStartupEnabled();

        foreach (var item in _scaleItems)
        {
            item.Checked = Math.Abs((double)item.Tag! - _config.Scale) < 0.05;
        }
        foreach (var item in _feelItems)
        {
            item.Checked = (SwingFeel)item.Tag! == _config.SwingFeel;
        }

        _notifyIcon.Text = _config.Enabled
            ? "Navia Gunbrella Cursor (Active)"
            : "Navia Gunbrella Cursor (Paused)";
    }

    private static bool IsStartupEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegKey, false);
            return key?.GetValue(RunValueName) != null;
        }
        catch
        {
            return false;
        }
    }

    private void ToggleStartup()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegKey, true);
            if (key == null) return;
            if (IsStartupEnabled())
            {
                key.DeleteValue(RunValueName, false);
            }
            else
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath))
                {
                    key.SetValue(RunValueName, $"\"{exePath}\"");
                }
            }
            SyncChecks();
        }
        catch
        {
            // Ignore registry permission issues.
        }
    }

    private Icon BuildTrayIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            using var bgBrush = new SolidBrush(Color.FromArgb(245, 32, 29, 36));
            using var borderPen = new Pen(Color.FromArgb(255, 255, 218, 86), 2.4f);
            g.FillEllipse(bgBrush, 1.5f, 1.5f, 29f, 29f);
            g.DrawEllipse(borderPen, 1.5f, 1.5f, 29f, 29f);

            g.DrawImage(_assets.Gunbrella, 5f, 5f, 22f, 22f);
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
    }

    private void ExitCleanly()
    {
        _notifyIcon.Visible = false;
        _overlay.Close();
        _overlay.Dispose();
        _cursorHider.Restore();
        _cursorHider.Dispose();
        _trayIcon.Dispose();
        _notifyIcon.Dispose();
        _assets.Dispose();
        ExitThread();
    }

    protected override void ExitThreadCore()
    {
        CursorHider.RestoreSystemCursorsForce();
        base.ExitThreadCore();
    }
}
