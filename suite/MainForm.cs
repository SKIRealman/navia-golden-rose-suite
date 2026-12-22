using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NaviaGoldenRoseSuite;

public sealed class MainForm : Form
{
    private readonly SuiteOrchestrator _orch;
    private readonly NotifyIcon _trayIcon;
    private readonly Bitmap? _roseLogo;
    private readonly Bitmap? _chibiPreview;

    private readonly Button _btnStartAll;
    private readonly Button _btnStopAll;
    private readonly Label _lblStateBanner;
    private readonly CheckBox _chkCursor;
    private readonly CheckBox _chkWallpaper;
    private readonly CheckBox _chkAccent;
    private readonly CheckBox _chkWindhawk;
    private readonly TextBox _txtYouTube;
    private readonly Label _lblWallpaperSource;
    private readonly Label _lblStatus;
    private readonly Button _btnLively;
    private readonly Button _btnBrowseMp4;
    private readonly Button _btnCacheYt;
    private readonly Button _btnInstallUiAccess;
    private readonly System.Threading.CancellationTokenSource _signalCts = new();

    private bool _busy;
    private bool _allowClose;
    private Point _dragStart;
    private bool _dragging;

    public MainForm(SuiteOrchestrator orchestrator, bool headlessTestMode = false, System.Threading.EventWaitHandle? showSignal = null)
    {
        _orch = orchestrator;
        _orch.LogLine += AppendStatus;

        if (showSignal != null)
        {
            _ = Task.Run(() =>
            {
                while (!_signalCts.IsCancellationRequested)
                {
                    if (showSignal.WaitOne(350))
                    {
                        try { BeginInvoke(BringToFrontKeepOpen); } catch { }
                    }
                }
            });
        }

        string rosePath = Path.Combine(_orch.ThemeDir, "assets", "navia_start_rose_hover.png");
        if (File.Exists(rosePath)) _roseLogo = new Bitmap(rosePath);
        string chibiPath = Path.Combine(_orch.RootDir, "assets", "sprites", "navia_dangle_01.png");
        if (!File.Exists(chibiPath))
            chibiPath = Path.Combine(_orch.RootDir, "navia-gunbrella-cursor", "assets", "sprites", "navia_dangle_01.png");
        if (File.Exists(chibiPath)) _chibiPreview = new Bitmap(chibiPath);

        Text = "Navia Golden Rose — All-in-One Desktop Suite";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        Size = new Size(620, 610);
        BackColor = Color.FromArgb(32, 22, 11);
        DoubleBuffered = true;

        // Custom drag-bar & minimize (to taskbar) / close controls
        var btnMin = CreateTopIconButton("—", Width - 78, 14, (_, _) => WindowState = FormWindowState.Minimized);
        var btnClose = CreateTopIconButton("×", Width - 44, 14, (_, _) => ClosePanelCleanly());
        Controls.Add(btnMin);
        Controls.Add(btnClose);

        // SIDE-BY-SIDE EXPLICIT START ALL & STOP ALL BUTTONS (Always visible & window stays open!)
        _btnStartAll = new Button
        {
            Location = new Point(32, 110),
            Size = new Size(274, 58),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            ForeColor = Color.FromArgb(28, 18, 8),
            BackColor = Color.FromArgb(245, 206, 94),
            Cursor = Cursors.Hand,
            UseMnemonic = false,
            Text = "✦  START ALL  ✦"
        };
        _btnStartAll.FlatAppearance.BorderSize = 2;
        _btnStartAll.FlatAppearance.BorderColor = Color.FromArgb(255, 245, 186);
        _btnStartAll.FlatAppearance.MouseOverBackColor = Color.FromArgb(255, 224, 124);
        _btnStartAll.FlatAppearance.MouseDownBackColor = Color.FromArgb(212, 162, 54);
        _btnStartAll.Click += async (_, _) => await StartAllAsync();
        Controls.Add(_btnStartAll);

        _btnStopAll = new Button
        {
            Location = new Point(316, 110),
            Size = new Size(272, 58),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(255, 244, 224),
            BackColor = Color.FromArgb(138, 42, 34),
            Cursor = Cursors.Hand,
            UseMnemonic = false,
            Text = "■  STOP & RESTORE ALL"
        };
        _btnStopAll.FlatAppearance.BorderSize = 2;
        _btnStopAll.FlatAppearance.BorderColor = Color.FromArgb(245, 206, 94);
        _btnStopAll.FlatAppearance.MouseOverBackColor = Color.FromArgb(172, 54, 44);
        _btnStopAll.FlatAppearance.MouseDownBackColor = Color.FromArgb(110, 30, 24);
        _btnStopAll.Click += async (_, _) => await StopAllAsync();
        Controls.Add(_btnStopAll);

        _lblStateBanner = new Label
        {
            Location = new Point(32, 174),
            Size = new Size(Width - 64, 24),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(245, 214, 124),
            BackColor = Color.FromArgb(46, 32, 15),
            TextAlign = ContentAlignment.MiddleCenter,
            UseMnemonic = false,
            Text = "○  READY — Click START ALL or STOP & RESTORE ALL anytime"
        };
        Controls.Add(_lblStateBanner);

        // 4 Toggle Checkboxes (all enabled by default so START ALL activates all 4!)
        _chkCursor = CreateStyledCheck("Navia Gunbrella Chibi Cursor (UI Access — Above Taskbar & Start)", 36, 218, _orch.Config.EnableCursor);
        _chkWallpaper = CreateStyledCheck("Navia Live Wallpaper (Borderless 60fps Perfect Loop — Auto-Pauses)", 36, 248, _orch.Config.EnableWallpaper);
        _chkAccent = CreateStyledCheck("Windows Champagne-Gold Accent Colors (Auto Backup & Restore)", 36, 278, _orch.Config.EnableAccent);
        _chkWindhawk = CreateStyledCheck("Windhawk Golden Rose Shell (Taskbar + Start Menu + Notifications)", 36, 308, _orch.Config.EnableWindhawk);

        EventHandler saveToggles = (_, _) =>
        {
            _orch.Config.EnableCursor = _chkCursor.Checked;
            _orch.Config.EnableWallpaper = _chkWallpaper.Checked;
            _orch.Config.EnableAccent = _chkAccent.Checked;
            _orch.Config.EnableWindhawk = _chkWindhawk.Checked;
            _orch.Config.Save();
        };
        _chkCursor.CheckedChanged += saveToggles;
        _chkWallpaper.CheckedChanged += saveToggles;
        _chkAccent.CheckedChanged += saveToggles;
        _chkWindhawk.CheckedChanged += saveToggles;

        Controls.AddRange(new Control[] { _chkCursor, _chkWallpaper, _chkAccent, _chkWindhawk });

        // Live Wallpaper Source Section (Built-in Borderless MP4 Loop + Optional Lively Wallpaper)
        var lblWpHeader = new Label
        {
            Text = "LIVE WALLPAPER VIDEO (PERFECT-LOOP 1080P 60FPS MP4)",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(245, 212, 118),
            BackColor = Color.Transparent,
            Location = new Point(36, 356),
            AutoSize = true
        };
        Controls.Add(lblWpHeader);

        string initialSourceText = !string.IsNullOrWhiteSpace(_orch.Config.LocalVideoPath) && File.Exists(_orch.Config.LocalVideoPath)
            ? _orch.Config.LocalVideoPath
            : (File.Exists(_orch.DefaultLocalMp4) ? _orch.DefaultLocalMp4 : _orch.Config.YouTubeUrl);

        _txtYouTube = new TextBox
        {
            Location = new Point(36, 378),
            Size = new Size(Width - 72, 28),
            Font = new Font("Segoe UI", 9.5f),
            BackColor = Color.FromArgb(24, 16, 9),
            ForeColor = Color.FromArgb(255, 243, 210),
            BorderStyle = BorderStyle.FixedSingle,
            Text = initialSourceText
        };
        _txtYouTube.TextChanged += (_, _) =>
        {
            string val = _txtYouTube.Text.Trim();
            if (File.Exists(val))
            {
                _orch.Config.LocalVideoPath = val;
            }
            else if (val.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                _orch.Config.YouTubeUrl = val;
            }
            _orch.Config.Save();
        };
        Controls.Add(_txtYouTube);

        _btnBrowseMp4 = CreateSubButton("Pick Local MP4...", 36, 416, 174, (_, _) => BrowseLocalVideo());
        _btnLively = CreateSubButton("Optional: Lively App", 220, 416, 186, async (_, _) => await InstallOrOpenLivelyAsync());
        _btnCacheYt = CreateSubButton("Cache YT → MP4", 416, 416, 168, async (_, _) => await CacheYouTubeAsync());
        Controls.AddRange(new Control[] { _btnBrowseMp4, _btnLively, _btnCacheYt });

        _lblWallpaperSource = new Label
        {
            Location = new Point(36, 460),
            Size = new Size(388, 22),
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Color.FromArgb(228, 206, 156),
            BackColor = Color.Transparent
        };
        Controls.Add(_lblWallpaperSource);

        _btnInstallUiAccess = CreateSubButton("Cursor UIAccess ✓", 434, 456, 150, (_, _) => LaunchUiAccessInstaller());
        _btnInstallUiAccess.Height = 26;
        _btnInstallUiAccess.Font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
        Controls.Add(_btnInstallUiAccess);

        // Status Footer Box
        _lblStatus = new Label
        {
            Location = new Point(36, 496),
            Size = new Size(Width - 72, 84),
            Font = new Font("Segoe UI", 9f),
            ForeColor = Color.FromArgb(255, 242, 204),
            BackColor = Color.FromArgb(44, 30, 14),
            Padding = new Padding(10, 8, 10, 8),
            UseMnemonic = false,
            Text = "Ready — click START ALL to activate Cursor + Borderless 60fps Live Wallpaper + Golden Rose Taskbar/Start/Notifications, or STOP & RESTORE ALL anytime. This window stays open!"
        };
        Controls.Add(_lblStatus);

        // System Tray Icon & Window/Taskbar App Icon (Blooming Golden Rose!)
        var appIcon = BuildTrayIcon();
        Icon = appIcon;
        _trayIcon = new NotifyIcon
        {
            Icon = appIcon,
            Text = "Navia Golden Rose Suite (Click to open)",
            Visible = !headlessTestMode
        };
        var trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("Show Navia Suite Buttons Window", null, (_, _) => BringToFrontKeepOpen());
        trayMenu.Items.Add("✦ START ALL (Activate Navia Suite)", null, async (_, _) => await StartAllAsync());
        trayMenu.Items.Add("■ STOP & RESTORE ALL", null, async (_, _) => await StopAllAsync());
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Restore Default Windows & Exit", null, async (_, _) => await ExitAndRestoreAsync());
        _trayIcon.ContextMenuStrip = trayMenu;
        _trayIcon.DoubleClick += (_, _) => BringToFrontKeepOpen();

        MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { _dragging = true; _dragStart = e.Location; } };
        MouseMove += (_, e) => { if (_dragging) Location = new Point(Location.X + e.X - _dragStart.X, Location.Y + e.Y - _dragStart.Y); };
        MouseUp += (_, _) => _dragging = false;

        RefreshVisualState();
    }

    private Button CreateTopIconButton(string glyph, int x, int y, EventHandler onClick)
    {
        var b = new Button
        {
            Text = glyph,
            Location = new Point(x, y),
            Size = new Size(28, 28),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = Color.FromArgb(255, 232, 152),
            BackColor = Color.FromArgb(48, 33, 15),
            Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderColor = Color.FromArgb(140, 238, 198, 96);
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(95, 66, 26);
        b.Click += onClick;
        return b;
    }

    private CheckBox CreateStyledCheck(string text, int x, int y, bool initial) => new()
    {
        Text = text,
        Location = new Point(x, y),
        Size = new Size(Width - 72, 24),
        Checked = initial,
        UseMnemonic = false,
        Font = new Font("Segoe UI", 9.5f),
        ForeColor = Color.FromArgb(255, 242, 206),
        BackColor = Color.Transparent,
        Cursor = Cursors.Hand
    };

    private Button CreateSubButton(string text, int x, int y, int width, EventHandler onClick)
    {
        var b = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(width, 32),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(255, 236, 168),
            BackColor = Color.FromArgb(58, 39, 17),
            Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = Color.FromArgb(185, 244, 206, 98);
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(92, 62, 24);
        b.Click += onClick;
        return b;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        // Warm Velvet-Gold Silk gradient background
        using (var bg = new LinearGradientBrush(ClientRectangle,
            Color.FromArgb(255, 56, 38, 16), Color.FromArgb(255, 26, 17, 9), 70f))
        {
            g.FillRectangle(bg, ClientRectangle);
        }

        // Subtle sunlit golden bloom near top-left
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(-60, -60, 340, 260);
            using var pgb = new PathGradientBrush(gp)
            {
                CenterColor = Color.FromArgb(62, 255, 214, 96),
                SurroundColors = new[] { Color.FromArgb(0, 255, 200, 60) }
            };
            g.FillPath(pgb, gp);
        }

        // Metallic champagne-gold outer border + inner hairline
        using (var rimBrush = new LinearGradientBrush(ClientRectangle,
            Color.FromArgb(255, 255, 244, 176), Color.FromArgb(255, 192, 134, 34), 45f))
        using (var rimPen = new Pen(rimBrush, 3f))
        using (var innerPen = new Pen(Color.FromArgb(75, 248, 212, 108), 1f))
        {
            g.DrawRectangle(rimPen, 1.5f, 1.5f, Width - 3f, Height - 3f);
            g.DrawRectangle(innerPen, 9f, 9f, Width - 18f, Height - 18f);
        }

        // Header: Blooming Golden Rose Logo + Title + Chibi Navia badge
        if (_roseLogo != null)
        {
            g.DrawImage(_roseLogo, 28, 22, 64, 64);
        }
        using (var titleFont = new Font("Segoe UI", 16f, FontStyle.Bold))
        using (var subFont = new Font("Segoe UI", 9.5f))
        using (var goldBrush = new SolidBrush(Color.FromArgb(255, 255, 234, 152)))
        using (var creamBrush = new SolidBrush(Color.FromArgb(215, 244, 228, 188)))
        {
            g.DrawString("Navia Golden Rose Suite", titleFont, goldBrush, 104, 26);
            g.DrawString("One button: Cursor, Live Wallpaper, Accents & Shell", subFont, creamBrush, 106, 56);
        }

        if (_chibiPreview != null)
        {
            // Cute chibi Navia peeking cleanly at top-right beside the minimize buttons
            g.DrawImage(_chibiPreview, new Rectangle(Width - 144, 14, 52, 82));
        }

        // Divider line above checkboxes & wallpaper box
        using var divPen = new Pen(Color.FromArgb(95, 244, 204, 96), 1f);
        g.DrawLine(divPen, 32, 206, Width - 32, 206);
        g.DrawLine(divPen, 32, 342, Width - 32, 342);
    }

    private async Task StartAllAsync()
    {
        if (_busy) return;
        _busy = true;
        _btnStartAll.Enabled = false;
        _btnStopAll.Enabled = false;
        _btnStartAll.Text = "✦  STARTING...  ✦";
        try
        {
            await _orch.ActivateAllAsync();
        }
        finally
        {
            _busy = false;
            _btnStartAll.Enabled = true;
            _btnStopAll.Enabled = true;
            RefreshVisualState();
            // Keep the buttons page visibly open & in front even after Explorer restarts!
            BringToFrontKeepOpen();
        }
    }

    private async Task StopAllAsync()
    {
        if (_busy) return;
        _busy = true;
        _btnStartAll.Enabled = false;
        _btnStopAll.Enabled = false;
        _btnStopAll.Text = "■  STOPPING...";
        try
        {
            await _orch.DeactivateAllAsync();
        }
        finally
        {
            _busy = false;
            _btnStartAll.Enabled = true;
            _btnStopAll.Enabled = true;
            RefreshVisualState();
            // Keep the buttons page open so you can restart anytime!
            BringToFrontKeepOpen();
        }
    }

    private void BrowseLocalVideo()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Choose Local Live Wallpaper Video (MP4 / WMV / MOV)",
            Filter = "Video Files|*.mp4;*.wmv;*.mov;*.avi;*.mkv|All Files|*.*"
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _orch.Config.LocalVideoPath = dlg.FileName;
            _orch.Config.Save();
            _txtYouTube.Text = dlg.FileName;
            AppendStatus($"Selected local live wallpaper: {Path.GetFileName(dlg.FileName)}");
            RefreshVisualState();
        }
    }

    private async Task CacheYouTubeAsync()
    {
        if (_busy) return;
        _busy = true;
        _btnCacheYt.Enabled = false;
        AppendStatus("Downloading YouTube video to local offline MP4 via yt-dlp...");
        try
        {
            var (ok, msg) = await LiveWallpaperEngine.TryDownloadYouTubeToMp4Async(_orch.Config.YouTubeUrl, _orch.DefaultLocalMp4);
            AppendStatus(msg);
            if (ok)
            {
                _orch.Config.LocalVideoPath = _orch.DefaultLocalMp4;
                _orch.Config.Save();
                if (_orch.Wallpaper.IsRunning)
                {
                    var (_, wpMsg) = await _orch.Wallpaper.StartAsync(_orch.Config, _orch.DefaultLocalMp4, _orch.WallpaperDir, _orch.RoseThumbnailPath);
                    AppendStatus(wpMsg);
                }
            }
        }
        finally
        {
            _busy = false;
            _btnCacheYt.Enabled = true;
            RefreshVisualState();
        }
    }

    private async Task InstallOrOpenLivelyAsync()
    {
        var lively = LiveWallpaperEngine.DetectLively();
        if (lively.IsInstalled && lively.CanControlViaCli)
        {
            LiveWallpaperEngine.LaunchLivelyApp(lively);
            AppendStatus("Opened Lively Wallpaper — your Navia live wallpaper is managed automatically by the golden button!");
            return;
        }

        AppendStatus("Installing Lively Wallpaper (free, open-source) via winget — wait for the installer window to finish...");
        try
        {
            string wingetExe = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Microsoft\WindowsApps\winget.exe");

            if (File.Exists(wingetExe))
            {
                using var proc = Process.Start(new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -Command \"Write-Host 'Installing Lively Wallpaper (rocksdanister.LivelyWallpaper)...' -ForegroundColor Yellow; winget install --id {LiveWallpaperEngine.LivelyWingetId} -e --source winget --accept-package-agreements --accept-source-agreements; Write-Host ''; Write-Host 'Done! You can close this window and click ACTIVATE ALL in Navia Suite!' -ForegroundColor Green; Start-Sleep -Seconds 3\"",
                    UseShellExecute = true
                });
                if (proc != null)
                {
                    await proc.WaitForExitAsync();
                }

                var after = LiveWallpaperEngine.DetectLively();
                RefreshVisualState();
                if (after.IsInstalled)
                {
                    AppendStatus("✦ Lively Wallpaper installed! Click ACTIVATE ALL above to launch your borderless Navia live wallpaper!");
                    return;
                }
            }
        }
        catch { }

        // Fallback: open official Lively Wallpaper download page directly!
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = LiveWallpaperEngine.LivelyDownloadUrl,
                UseShellExecute = true
            });
            AppendStatus("Opened official Lively Wallpaper page (rocksdanister.com/lively) — download the Installer, then click ACTIVATE ALL!");
        }
        catch (Exception ex)
        {
            AppendStatus($"Download Lively Wallpaper from {LiveWallpaperEngine.LivelyDownloadUrl} ({ex.Message})");
        }
    }

    private void LaunchUiAccessInstaller()
    {
        if (File.Exists(_orch.InstallUiAccessBat))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _orch.InstallUiAccessBat,
                WorkingDirectory = _orch.RootDir,
                UseShellExecute = true
            });
            AppendStatus("Launched UIAccess installer — click Yes on UAC to install signed cursor to Program Files.");
        }
    }

    public void RefreshVisualState()
    {
        if (InvokeRequired) { BeginInvoke(RefreshVisualState); return; }

        bool active = _orch.IsSuiteActive || _orch.IsCursorRunning() || _orch.Wallpaper.IsRunning;
        _btnStartAll.Text = active ? "✦  RE-APPLY / START ALL  ✦" : "✦  START ALL  ✦";
        _btnStopAll.Text = "■  STOP & RESTORE ALL";

        if (active)
        {
            _lblStateBanner.Text = "●  ACTIVE — Navia Golden Rose Suite is running";
            _lblStateBanner.ForeColor = Color.FromArgb(148, 255, 174);
            _lblStateBanner.BackColor = Color.FromArgb(30, 52, 26);
        }
        else
        {
            _lblStateBanner.Text = "○  STOPPED — Default Windows active";
            _lblStateBanner.ForeColor = Color.FromArgb(245, 214, 124);
            _lblStateBanner.BackColor = Color.FromArgb(46, 32, 15);
        }

        bool hasLocal = (!string.IsNullOrWhiteSpace(_orch.Config.LocalVideoPath) && File.Exists(_orch.Config.LocalVideoPath))
                        || File.Exists(_orch.DefaultLocalMp4);
        string localName = !string.IsNullOrWhiteSpace(_orch.Config.LocalVideoPath) && File.Exists(_orch.Config.LocalVideoPath)
            ? Path.GetFileName(_orch.Config.LocalVideoPath)
            : Path.GetFileName(_orch.DefaultLocalMp4);

        var wh = _orch.InspectWindhawkStatus();
        var lively = LiveWallpaperEngine.DetectLively();
        string whText = wh.WindhawkExists ? $"Windhawk: {wh.InstalledCount}/3 mods" : "Windhawk: missing";
        string wpText = hasLocal
            ? (lively.IsInstalled && lively.CanControlViaCli
                ? $"Lively ✓ ({localName})"
                : $"60fps Loop ✓ ({localName})")
            : (lively.IsInstalled ? "Lively ✓ (YouTube Stream)" : "Pick MP4 or Install Lively");
        _lblWallpaperSource.Text = $"{wpText}  •  {whText}";

        if (lively.IsInstalled && lively.CanControlViaCli)
        {
            _btnLively.Text = "Lively Wallpaper ✓";
            _btnLively.BackColor = Color.FromArgb(58, 39, 17);
            _btnLively.ForeColor = Color.FromArgb(255, 236, 168);
        }
        else if (hasLocal)
        {
            _btnLively.Text = "Optional: Lively App";
            _btnLively.BackColor = Color.FromArgb(58, 39, 17);
            _btnLively.ForeColor = Color.FromArgb(255, 236, 168);
        }
        else
        {
            _btnLively.Text = "Install Lively Wallpaper";
            _btnLively.BackColor = Color.FromArgb(148, 102, 24);
            _btnLively.ForeColor = Color.FromArgb(255, 249, 224);
        }

        _btnInstallUiAccess.Text = _orch.IsUiAccessCursorInstalled()
            ? "Cursor UIAccess ✓"
            : "Install UIAccess";
    }

    private void AppendStatus(string line)
    {
        if (InvokeRequired) { BeginInvoke(() => AppendStatus(line)); return; }
        _lblStatus.Text = line;
    }

    private void BringToFrontKeepOpen()
    {
        if (InvokeRequired) { BeginInvoke(BringToFrontKeepOpen); return; }
        Show();
        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }
        TopMost = true;
        Activate();
        BringToFront();
        TopMost = false;
        RefreshVisualState();
    }

    private void ClosePanelCleanly()
    {
        // If using built-in WPF wallpaper (no Lively), minimize to taskbar so the wallpaper stays alive!
        if (_orch.Wallpaper.IsRunning && !_orch.Wallpaper.IsUsingLively)
        {
            WindowState = FormWindowState.Minimized;
            AppendStatus("Minimized to taskbar so built-in Live Wallpaper keeps playing. Click STOP & RESTORE ALL to stop it.");
            return;
        }
        _allowClose = true;
        Close();
    }

    private async Task ExitAndRestoreAsync()
    {
        if (_orch.IsSuiteActive || _orch.Wallpaper.IsRunning || _orch.IsCursorRunning())
        {
            await _orch.DeactivateAllAsync();
        }
        _allowClose = true;
        _trayIcon.Visible = false;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_allowClose && e.CloseReason == CloseReason.UserClosing && _orch.Wallpaper.IsRunning && !_orch.Wallpaper.IsUsingLively)
        {
            e.Cancel = true;
            WindowState = FormWindowState.Minimized;
            return;
        }
        _signalCts.Cancel();
        _signalCts.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _roseLogo?.Dispose();
        _chibiPreview?.Dispose();
        base.OnFormClosing(e);
    }

    private Icon BuildTrayIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (_roseLogo != null)
            {
                g.DrawImage(_roseLogo, 0, 0, 32, 32);
            }
            else
            {
                using var b = new SolidBrush(Color.FromArgb(255, 245, 206, 94));
                g.FillEllipse(b, 2, 2, 28, 28);
            }
        }
        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var tmp = Icon.FromHandle(hIcon);
            return (Icon)tmp.Clone();
        }
        finally
        {
            DesktopWallpaperAttach.DestroyIcon(hIcon);
        }
    }
}
