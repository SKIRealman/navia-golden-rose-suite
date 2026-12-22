using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace NaviaGunbrellaCursor;

public enum ShotParticleKind
{
    Shard,
    Ring,
    ShotRay,
    MuzzleStar
}

public sealed class SparkleParticle
{
    public ShotParticleKind Kind = ShotParticleKind.Shard;
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float Size;
    public float Length;
    public float Rotation;
    public float RotSpeed;
    public float Life;
    public float MaxLife;
    public Color FillColor;
}

public sealed class OverlayForm : Form
{
    private const int HOTKEY_ID_TOGGLE = 9001;
    private const int HOTKEY_ID_EXIT = 9002;

    private readonly SpriteAssets _assets;
    private readonly AppConfig _config;
    private readonly PhysicsEngine _physics = new();
    private readonly CursorHider _cursorHider;
    private readonly List<SparkleParticle> _particles = new();
    private readonly Random _rng = new();
    private readonly System.Windows.Forms.Timer _timer = new();

    private long _lastTicks;
    private float _elapsedSec;
    private float _shotGlowAlpha;
    private bool _prevLButtonDown;
    private bool _prevRButtonDown;
    private int _topmostTickCounter;
    private int _desktopCheckCounter;
    private bool _isActive = true;
    private bool _suspendedForSecureDesktop;
    private IntPtr _desktopSwitchHook;
    private readonly NativeMethods.WinEventDelegate _desktopSwitchDelegate;

    private Bitmap? _frameBuffer;
    private int _canvasW;
    private int _canvasH;
    private int _hotspotX;
    private int _hotspotY;
    private double _bufferScale = -1;

    public event Action? ToggleRequestedByHotkey;
    public event Action? ExitRequestedByHotkey;

    public OverlayForm(SpriteAssets assets, AppConfig config, CursorHider cursorHider)
    {
        _assets = assets;
        _config = config;
        _cursorHider = cursorHider;
        _desktopSwitchDelegate = OnDesktopSwitchEvent;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = false;
        BackColor = Color.Black;
        Width = 1;
        Height = 1;

        RebuildCanvasForScale(_config.Scale);

        _timer.Interval = Math.Max(7, 1000 / Math.Clamp(_config.TargetFps, 30, 144));
        _timer.Tick += OnTick;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style = NativeMethods.WS_POPUP;
            cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                        | NativeMethods.WS_EX_TRANSPARENT
                        | NativeMethods.WS_EX_TOPMOST
                        | NativeMethods.WS_EX_TOOLWINDOW
                        | NativeMethods.WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_HOTKEY)
        {
            int id = m.WParam.ToInt32();
            if (id == HOTKEY_ID_TOGGLE)
            {
                ToggleRequestedByHotkey?.Invoke();
                return;
            }
            if (id == HOTKEY_ID_EXIT)
            {
                ExitRequestedByHotkey?.Invoke();
                return;
            }
        }
        base.WndProc(ref m);
    }

    public void StartOverlay()
    {
        if (!IsHandleCreated) CreateHandle();

        // Global emergency hotkeys:
        //   Ctrl + Alt + Shift + N = Pause / Resume (restores OS cursor)
        //   Ctrl + Alt + Shift + X = Exit cleanly
        uint mods = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_SHIFT | NativeMethods.MOD_NOREPEAT;
        NativeMethods.RegisterHotKey(Handle, HOTKEY_ID_TOGGLE, mods, (uint)Keys.N);
        NativeMethods.RegisterHotKey(Handle, HOTKEY_ID_EXIT, mods, (uint)Keys.X);

        if (_desktopSwitchHook == IntPtr.Zero)
        {
            _desktopSwitchHook = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_DESKTOPSWITCH,
                NativeMethods.EVENT_SYSTEM_DESKTOPSWITCH,
                IntPtr.Zero,
                _desktopSwitchDelegate,
                0,
                0,
                NativeMethods.WINEVENT_OUTOFCONTEXT);
        }

        _isActive = _config.Enabled;
        if (_isActive && NativeMethods.GetCursorPos(out var pt))
        {
            _physics.Reset(pt.X, pt.Y);
        }

        _cursorHider.SetHidden(_isActive && _config.HideSystemCursor);
        _lastTicks = System.Diagnostics.Stopwatch.GetTimestamp();
        _timer.Start();

        if (_isActive)
        {
            RenderAndBlitCurrentCursor();
            NativeMethods.SetWindowPos(
                Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }
        else
        {
            Hide();
        }
    }

    public void ApplyConfig()
    {
        RebuildCanvasForScale(_config.Scale);
        _timer.Interval = Math.Max(7, 1000 / Math.Clamp(_config.TargetFps, 30, 144));
        _isActive = _config.Enabled;

        if (_isActive)
        {
            _cursorHider.SetHidden(_config.HideSystemCursor);
            RenderAndBlitCurrentCursor();
            NativeMethods.SetWindowPos(
                Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }
        else
        {
            _suspendedForSecureDesktop = false;
            _cursorHider.Restore();
            _particles.Clear();
            Hide();
        }
    }

    private void OnDesktopSwitchEvent(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (!_isActive) return;

        if (!NativeMethods.IsInputDesktopAccessible() || !NativeMethods.GetCursorPos(out var pt))
        {
            EnterSecureDesktopFallback();
        }
        else if (_suspendedForSecureDesktop)
        {
            ExitSecureDesktopFallback(pt);
        }
    }

    private void EnterSecureDesktopFallback()
    {
        if (_suspendedForSecureDesktop) return;
        _suspendedForSecureDesktop = true;
        // Restore the standard Windows cursor immediately so the pointer stays clearly visible
        // on UAC Admin prompts (Secure Desktop), Lock Screen, and Ctrl+Alt+Del.
        _cursorHider.Restore();
        CursorHider.RestoreSystemCursorsForce();
        _particles.Clear();
        if (Visible) Hide();
    }

    private void ExitSecureDesktopFallback(NativeMethods.POINT pt)
    {
        _suspendedForSecureDesktop = false;
        _physics.Reset(pt.X, pt.Y);
        _lastTicks = System.Diagnostics.Stopwatch.GetTimestamp();
        if (_isActive)
        {
            _cursorHider.SetHidden(_config.HideSystemCursor);
            RenderAndBlitAt(pt.X, pt.Y);
            NativeMethods.SetWindowPos(
                Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }
    }

    private void RebuildCanvasForScale(double scale)
    {
        if (Math.Abs(_bufferScale - scale) < 0.001 && _frameBuffer != null) return;
        _bufferScale = scale;

        float gunW = (float)(_assets.BaseGunbrellaDrawWidth * scale);
        float gunH = gunW * (_assets.Gunbrella.Height / (float)_assets.Gunbrella.Width);
        float chibiH = (float)(_assets.BaseChibiDrawHeight * scale);

        // Generous margins on top-left too so the Ceremonial Crystalshot shotgun blast cone never clips!
        int padLeft = (int)Math.Ceiling(Math.Max(92 * scale, chibiH * 1.08f));
        int padTop = (int)Math.Ceiling(Math.Max(96 * scale, chibiH * 0.80f));
        int padRight = (int)Math.Ceiling(gunW + Math.Max(98 * scale, chibiH * 1.24f));
        int padBottom = (int)Math.Ceiling(gunH + chibiH * 1.18f);

        _hotspotX = padLeft;
        _hotspotY = padTop;
        _canvasW = Math.Max(280, padLeft + padRight);
        _canvasH = Math.Max(280, padTop + padBottom);

        _frameBuffer?.Dispose();
        _frameBuffer = new Bitmap(_canvasW, _canvasH, PixelFormat.Format32bppPArgb);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (!_isActive) return;

        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        float dt = Math.Clamp((float)(now - _lastTicks) / System.Diagnostics.Stopwatch.Frequency, 0.001f, 0.05f);
        _lastTicks = now;
        _elapsedSec += dt;
        _shotGlowAlpha = Math.Max(0f, _shotGlowAlpha - dt * 5.2f);

        if (++_desktopCheckCounter >= 10 || _suspendedForSecureDesktop)
        {
            _desktopCheckCounter = 0;
            if (!NativeMethods.IsInputDesktopAccessible())
            {
                EnterSecureDesktopFallback();
                return;
            }
        }

        if (!NativeMethods.GetCursorPos(out var pt))
        {
            EnterSecureDesktopFallback();
            return;
        }

        if (_suspendedForSecureDesktop)
        {
            ExitSecureDesktopFallback(pt);
        }

        bool lDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_LBUTTON) & 0x8000) != 0;
        bool rDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_RBUTTON) & 0x8000) != 0;
        if ((lDown && !_prevLButtonDown) || (rDown && !_prevRButtonDown))
        {
            _physics.TriggerClick();
            if (_config.ClickSparkles)
            {
                _shotGlowAlpha = 1.0f;
                SpawnCeremonialCrystalshot(rDown && !lDown);
            }
        }
        _prevLButtonDown = lDown;
        _prevRButtonDown = rDown;

        _physics.Update(pt.X, pt.Y, dt, _config.SwingFeel, _assets.ChibiFrames.Count);
        UpdateParticles(dt);

        // Every frame: if ANY window (taskbar, taskbar tab preview, dropdown, tooltip) jumped ahead of us,
        // immediately re-promote to the top of the HWND_TOPMOST stack!
        if (NativeMethods.GetWindow(Handle, NativeMethods.GW_HWNDPREV) != IntPtr.Zero || ++_topmostTickCounter >= 30)
        {
            _topmostTickCounter = 0;
            NativeMethods.SetWindowPos(
                Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }

        RenderAndBlitAt(pt.X, pt.Y);
    }

    /// <summary>
    /// Fires a compact, punchy Navia "Ceremonial Crystalshot" shotgun Geo blast from the gunbrella tip:
    /// white-gold starburst muzzle flash + directional golden blast rays along the barrel cone +
    /// expanding golden shockwave ring + faceted Geo crystal shards!
    /// </summary>
    private void SpawnCeremonialCrystalshot(bool rightClick)
    {
        float s = (float)_config.Scale;
        // Barrel points diagonally top-left (-135 deg = -2.356 rad)
        const float barrelRad = -MathF.PI * 0.75f;

        // 1. Radiant white-gold starburst muzzle flash right at the cannon tip!
        _particles.Add(new SparkleParticle
        {
            Kind = ShotParticleKind.MuzzleStar,
            X = _hotspotX - 4f * s,
            Y = _hotspotY - 4f * s,
            Vx = -24f * s,
            Vy = -24f * s,
            Size = 18f * s,
            Rotation = (float)(_rng.NextDouble() * Math.PI * 0.25),
            Life = 0f,
            MaxLife = 0.16f,
            FillColor = rightClick ? Color.FromArgb(175, 225, 255) : Color.FromArgb(255, 224, 72)
        });

        // 2. Golden Geo shockwave ring expanding slightly forward along barrel
        _particles.Add(new SparkleParticle
        {
            Kind = ShotParticleKind.Ring,
            X = _hotspotX - 6f * s,
            Y = _hotspotY - 6f * s,
            Vx = -32f * s,
            Vy = -32f * s,
            Size = 6f * s,
            Life = 0f,
            MaxLife = 0.22f,
            FillColor = rightClick ? Color.FromArgb(130, 210, 255) : Color.FromArgb(255, 214, 64)
        });

        // 3. Directional Ceremonial Crystalshot shotgun rays blasting forward in a crisp cone!
        int rayCount = rightClick ? 5 : 6;
        for (int i = 0; i < rayCount; i++)
        {
            float spreadFrac = (i / (float)(rayCount - 1)) - 0.5f; // -0.5..+0.5
            float angle = barrelRad + spreadFrac * 0.92f + (float)((_rng.NextDouble() - 0.5) * 0.14);
            float speed = (float)(165 + _rng.NextDouble() * 145) * s;
            _particles.Add(new SparkleParticle
            {
                Kind = ShotParticleKind.ShotRay,
                X = _hotspotX + MathF.Cos(angle) * 5f * s,
                Y = _hotspotY + MathF.Sin(angle) * 5f * s,
                Vx = MathF.Cos(angle) * speed,
                Vy = MathF.Sin(angle) * speed,
                Size = (float)(3.2 + _rng.NextDouble() * 2.2) * s,
                Length = (float)(16.0 + _rng.NextDouble() * 14.0) * s,
                Rotation = angle,
                Life = 0f,
                MaxLife = (float)(0.16 + _rng.NextDouble() * 0.10),
                FillColor = (i % 2 == 0) ? Color.FromArgb(255, 232, 92) : Color.FromArgb(255, 252, 224)
            });
        }

        // 4. Faceted golden Geo crystal shards + subtle Fontaine blue diamond sparks!
        int shardCount = rightClick ? 5 : 7;
        for (int i = 0; i < shardCount; i++)
        {
            float angle = barrelRad + (float)((_rng.NextDouble() - 0.5) * 1.45);
            float speed = (float)(110 + _rng.NextDouble() * 165) * s;
            Color fill = (i % 4 == 0)
                ? Color.FromArgb(140, 210, 255) // Fontaine blue diamond accent
                : (i % 2 == 0)
                    ? Color.FromArgb(255, 216, 62) // Radiant Geo gold
                    : Color.FromArgb(255, 246, 184); // Warm crystal highlight

            _particles.Add(new SparkleParticle
            {
                Kind = ShotParticleKind.Shard,
                X = _hotspotX + MathF.Cos(angle) * 4f * s,
                Y = _hotspotY + MathF.Sin(angle) * 4f * s,
                Vx = MathF.Cos(angle) * speed,
                Vy = MathF.Sin(angle) * speed,
                Size = (float)(4.8 + _rng.NextDouble() * 4.5) * s,
                Rotation = (float)(_rng.NextDouble() * Math.PI),
                RotSpeed = (float)((_rng.NextDouble() - 0.5) * 11.0),
                Life = 0f,
                MaxLife = (float)(0.22 + _rng.NextDouble() * 0.14),
                FillColor = fill
            });
        }
    }

    private void UpdateParticles(float dt)
    {
        float s = (float)_config.Scale;
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Life += dt;
            if (p.Life >= p.MaxLife)
            {
                _particles.RemoveAt(i);
                continue;
            }
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;

            switch (p.Kind)
            {
                case ShotParticleKind.Ring:
                    p.Size += 125f * s * dt;
                    p.Vx *= MathF.Pow(0.15f, dt);
                    p.Vy *= MathF.Pow(0.15f, dt);
                    break;
                case ShotParticleKind.MuzzleStar:
                    p.Size += 48f * s * dt;
                    break;
                case ShotParticleKind.ShotRay:
                    p.Vx *= MathF.Pow(0.06f, dt);
                    p.Vy *= MathF.Pow(0.06f, dt);
                    p.Length *= MathF.Pow(0.28f, dt);
                    break;
                case ShotParticleKind.Shard:
                    p.Vx *= MathF.Pow(0.08f, dt);
                    p.Vy *= MathF.Pow(0.08f, dt);
                    p.Vy += 110f * s * dt;
                    p.Rotation += p.RotSpeed * dt;
                    break;
            }
        }
    }

    private void RenderAndBlitCurrentCursor()
    {
        if (NativeMethods.GetCursorPos(out var pt))
        {
            RenderAndBlitAt(pt.X, pt.Y);
        }
    }

    private void RenderAndBlitAt(int cursorX, int cursorY)
    {
        if (_frameBuffer == null || !IsHandleCreated) return;

        using (var g = Graphics.FromImage(_frameBuffer))
        {
            g.Clear(Color.Transparent);
            RenderScene(g, _hotspotX, _hotspotY, (float)_config.Scale, _physics, _assets, _particles,
                twinkleTime: _elapsedSec, shotGlowAlpha: _shotGlowAlpha, drawDebugPivots: false);
        }

        IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
        IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
        IntPtr hBitmap = IntPtr.Zero;
        IntPtr oldBitmap = IntPtr.Zero;

        try
        {
            hBitmap = _frameBuffer.GetHbitmap(Color.FromArgb(0));
            oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);

            var size = new NativeMethods.SIZE(_canvasW, _canvasH);
            var ptSrc = new NativeMethods.POINT(0, 0);
            var ptDst = new NativeMethods.POINT(cursorX - _hotspotX, cursorY - _hotspotY);
            var blend = new NativeMethods.BLENDFUNCTION
            {
                BlendOp = NativeMethods.AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = NativeMethods.AC_SRC_ALPHA
            };

            NativeMethods.UpdateLayeredWindow(
                Handle, screenDc, ref ptDst, ref size, memDc, ref ptSrc, 0, ref blend, NativeMethods.ULW_ALPHA);
        }
        finally
        {
            if (oldBitmap != IntPtr.Zero) NativeMethods.SelectObject(memDc, oldBitmap);
            if (hBitmap != IntPtr.Zero) NativeMethods.DeleteObject(hBitmap);
            NativeMethods.DeleteDC(memDc);
            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    public static void RenderScene(
        Graphics g,
        float hotspotX,
        float hotspotY,
        float scale,
        PhysicsEngine physics,
        SpriteAssets assets,
        IReadOnlyList<SparkleParticle>? particles,
        float twinkleTime = 0f,
        float shotGlowAlpha = 0f,
        bool drawDebugPivots = false)
    {
        g.CompositingMode = CompositingMode.SourceOver;
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var gm = assets.GunbrellaMeta;
        float gunW = assets.BaseGunbrellaDrawWidth * scale;
        float gunH = gunW * (assets.Gunbrella.Height / (float)assets.Gunbrella.Width);

        float tipLocalX = gm.TipX * gunW;
        float tipLocalY = gm.TipY * gunH;
        float gripLocalX = gm.HandleGripX * gunW;
        float gripLocalY = gm.HandleGripY * gunH;

        float dx = gripLocalX - tipLocalX;
        float dy = gripLocalY - tipLocalY;
        float len = MathF.Max(1f, MathF.Sqrt(dx * dx + dy * dy));
        float ux = dx / len;
        float uy = dy / len;

        float recoilShift = physics.RecoilAmount * 6.5f * scale;
        float gunDrawX = hotspotX - tipLocalX + ux * recoilShift;
        float gunDrawY = hotspotY - tipLocalY + uy * recoilShift;

        float pivotX = gunDrawX + gripLocalX;
        float pivotY = gunDrawY + gripLocalY;

        float tipRecoilX = hotspotX + ux * recoilShift;
        float tipRecoilY = hotspotY + uy * recoilShift;
        if (Math.Abs(physics.GunbrellaAngleOffsetRad) > 0.0005f)
        {
            float relX = pivotX - tipRecoilX;
            float relY = pivotY - tipRecoilY;
            float ca = MathF.Cos(physics.GunbrellaAngleOffsetRad);
            float sa = MathF.Sin(physics.GunbrellaAngleOffsetRad);
            pivotX = tipRecoilX + (relX * ca - relY * sa);
            pivotY = tipRecoilY + (relX * sa + relY * ca);
        }

        int frameIdx = ((int)MathF.Floor(physics.AnimFrameAccumulator)) % assets.ChibiFrames.Count;
        if (frameIdx < 0) frameIdx += assets.ChibiFrames.Count;
        var (chibiBmp, chibiMeta) = assets.ChibiFrames[frameIdx];

        float chibiH = assets.BaseChibiDrawHeight * scale;
        float chibiW = chibiH * (chibiBmp.Width / (float)chibiBmp.Height);
        float gripOffsetX = chibiMeta.GripPivotX * chibiW;
        float gripOffsetY = chibiMeta.GripPivotY * chibiH;
        float chibiPivotY = pivotY + physics.BobOffsetY * 0.15f * scale;

        void DrawGunbrellaLayer()
        {
            var gunState = g.Save();
            if (Math.Abs(physics.GunbrellaAngleOffsetRad) > 0.0005f)
            {
                g.TranslateTransform(tipRecoilX, tipRecoilY);
                g.RotateTransform(physics.GunbrellaAngleOffsetRad * (180f / MathF.PI));
                g.TranslateTransform(-tipRecoilX, -tipRecoilY);
            }

            if (shotGlowAlpha > 0.02f)
            {
                // Brief warm golden Geo energy flash on the gunbrella during Ceremonial Crystalshot!
                using var ia = new ImageAttributes();
                float glow = shotGlowAlpha * 0.36f;
                var cm = new ColorMatrix
                {
                    Matrix00 = 1f + glow * 0.7f,
                    Matrix11 = 1f + glow * 0.5f,
                    Matrix22 = 1f,
                    Matrix33 = 1f,
                    Matrix40 = glow * 0.45f,
                    Matrix41 = glow * 0.30f,
                    Matrix42 = 0f,
                    Matrix44 = 1f
                };
                ia.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                var destRect = new Rectangle((int)MathF.Round(gunDrawX), (int)MathF.Round(gunDrawY),
                    (int)MathF.Round(gunW), (int)MathF.Round(gunH));
                g.DrawImage(assets.Gunbrella, destRect, 0, 0, assets.Gunbrella.Width, assets.Gunbrella.Height, GraphicsUnit.Pixel, ia);
            }
            else
            {
                g.DrawImage(assets.Gunbrella, gunDrawX, gunDrawY, gunW, gunH);
            }
            g.Restore(gunState);
        }

        void DrawChibiLayer(Bitmap bmp)
        {
            var chibiState = g.Save();
            g.TranslateTransform(pivotX, chibiPivotY);
            g.RotateTransform(physics.AngleRad * (180f / MathF.PI));
            g.DrawImage(bmp, -gripOffsetX, -gripOffsetY, chibiW, chibiH);
            g.Restore(chibiState);
        }

        if (assets.HandsOverlay != null)
        {
            DrawChibiLayer(chibiBmp);
            DrawGunbrellaLayer();
            DrawChibiLayer(assets.HandsOverlay);
        }
        else
        {
            DrawGunbrellaLayer();
            DrawChibiLayer(chibiBmp);
        }

        // Crisp glowing Yellow Shine Star right on the gunbrella's exact mouse hotspot tip!
        DrawTipShineStar(g, hotspotX, hotspotY, scale, twinkleTime, shotGlowAlpha);

        // Ceremonial Crystalshot click burst particles!
        if (particles != null)
        {
            foreach (var p in particles)
            {
                float t = Math.Clamp(p.Life / p.MaxLife, 0f, 1f);
                int alpha = (int)Math.Clamp((1f - t * t) * 255f, 0f, 255f);
                if (alpha <= 2) continue;

                switch (p.Kind)
                {
                    case ShotParticleKind.Ring:
                    {
                        using var outlinePen = new Pen(Color.FromArgb(alpha, 38, 24, 10), Math.Max(1.6f, 3.2f * scale * (1f - t)));
                        using var ringPen = new Pen(Color.FromArgb(alpha, p.FillColor), Math.Max(1.2f, 2.2f * scale * (1f - t * 0.65f)));
                        g.DrawEllipse(outlinePen, p.X - p.Size, p.Y - p.Size, p.Size * 2f, p.Size * 2f);
                        g.DrawEllipse(ringPen, p.X - p.Size, p.Y - p.Size, p.Size * 2f, p.Size * 2f);
                        break;
                    }
                    case ShotParticleKind.MuzzleStar:
                    {
                        // Radiant 8-point Ceremonial Crystalshot muzzle flash burst!
                        float rOut = p.Size * (1f + t * 0.35f);
                        float rMid = rOut * 0.56f;
                        float rIn = rOut * 0.24f;
                        PointF[] burst = new PointF[16];
                        for (int k = 0; k < 16; k++)
                        {
                            float ang = p.Rotation + k * (MathF.PI / 8f);
                            float r = (k % 2 == 1) ? rIn : ((k % 4 == 0) ? rOut : rMid);
                            burst[k] = new PointF(p.X + MathF.Cos(ang) * r, p.Y + MathF.Sin(ang) * r);
                        }
                        using var glowBrush = new SolidBrush(Color.FromArgb((int)(alpha * 0.45f), 255, 200, 45));
                        g.FillEllipse(glowBrush, p.X - rOut * 0.85f, p.Y - rOut * 0.85f, rOut * 1.7f, rOut * 1.7f);
                        using var pen = new Pen(Color.FromArgb(alpha, 34, 22, 10), Math.Max(1.2f, 1.8f * scale));
                        using var goldBrush = new SolidBrush(Color.FromArgb(alpha, p.FillColor));
                        using var coreBrush = new SolidBrush(Color.FromArgb(alpha, 255, 253, 238));
                        g.FillPolygon(goldBrush, burst);
                        g.DrawPolygon(pen, burst);
                        float cr = rOut * 0.34f;
                        g.FillEllipse(coreBrush, p.X - cr, p.Y - cr, cr * 2f, cr * 2f);
                        break;
                    }
                    case ShotParticleKind.ShotRay:
                    {
                        // Sharp directional golden Geo blast streak shooting along the shotgun cone!
                        float ca = MathF.Cos(p.Rotation), sa = MathF.Sin(p.Rotation);
                        float nx = -sa, ny = ca;
                        float wHalf = p.Size * (1f - t * 0.5f) * 0.5f;
                        PointF[] ray =
                        {
                            new(p.X + ca * p.Length, p.Y + sa * p.Length),
                            new(p.X + nx * wHalf, p.Y + ny * wHalf),
                            new(p.X - ca * (p.Length * 0.32f), p.Y - sa * (p.Length * 0.32f)),
                            new(p.X - nx * wHalf, p.Y - ny * wHalf)
                        };
                        using var pen = new Pen(Color.FromArgb((int)(alpha * 0.85f), 42, 26, 8), Math.Max(1.0f, 1.4f * scale));
                        using var brush = new SolidBrush(Color.FromArgb(alpha, p.FillColor));
                        g.FillPolygon(brush, ray);
                        g.DrawPolygon(pen, ray);
                        break;
                    }
                    case ShotParticleKind.Shard:
                    {
                        float sz = p.Size * (1f - t * 0.32f);
                        var pState = g.Save();
                        g.TranslateTransform(p.X, p.Y);
                        g.RotateTransform(p.Rotation * (180f / MathF.PI));
                        PointF[] diamond =
                        {
                            new(0f, -sz),
                            new(sz * 0.52f, 0f),
                            new(0f, sz),
                            new(-sz * 0.52f, 0f)
                        };
                        using var brush = new SolidBrush(Color.FromArgb(alpha, p.FillColor));
                        using var pen = new Pen(Color.FromArgb(alpha, 24, 18, 12), Math.Max(1.1f, 1.5f * scale));
                        g.FillPolygon(brush, diamond);
                        g.DrawPolygon(pen, diamond);
                        g.Restore(pState);
                        break;
                    }
                }
            }
        }

        if (drawDebugPivots)
        {
            using var tipPen = new Pen(Color.Red, 2f);
            g.DrawEllipse(tipPen, hotspotX - 5, hotspotY - 5, 10, 10);
            using var gripPen = new Pen(Color.Lime, 2f);
            g.DrawEllipse(gripPen, pivotX - 5, pivotY - 5, 10, 10);
        }
    }

    private static void DrawTipShineStar(Graphics g, float x, float y, float scale, float time, float shotGlow)
    {
        float pulse = 1f + MathF.Sin(time * 5.2f) * 0.11f + shotGlow * 0.32f;
        float outerR = 8.6f * scale * pulse;
        float innerR = 2.4f * scale * pulse;

        // Soft glowing golden aura behind the shine star
        float glowR = outerR * 1.45f;
        using (var glowPath = new GraphicsPath())
        {
            glowPath.AddEllipse(x - glowR, y - glowR, glowR * 2f, glowR * 2f);
            using var pgb = new PathGradientBrush(glowPath)
            {
                CenterColor = Color.FromArgb((int)Math.Clamp(145 + shotGlow * 95, 0, 240), 255, 224, 72),
                SurroundColors = new[] { Color.FromArgb(0, 255, 200, 40) }
            };
            g.FillEllipse(pgb, x - glowR, y - glowR, glowR * 2f, glowR * 2f);
        }

        // Main crisp 4-point yellow shine star
        PointF[] star =
        {
            new(x, y - outerR),
            new(x + innerR, y - innerR),
            new(x + outerR, y),
            new(x + innerR, y + innerR),
            new(x, y + outerR),
            new(x - innerR, y + innerR),
            new(x - outerR, y),
            new(x - innerR, y - innerR),
        };
        using (var outlinePen = new Pen(Color.FromArgb(245, 36, 24, 8), Math.Max(1.4f, 1.9f * scale)) { LineJoin = LineJoin.Round })
        using (var goldBrush = new SolidBrush(Color.FromArgb(255, 255, 226, 78)))
        {
            g.DrawPolygon(outlinePen, star);
            g.FillPolygon(goldBrush, star);
        }

        // Bright white-gold core sparkle right on exact click pixel
        float cOut = outerR * 0.46f;
        float cIn = innerR * 0.48f;
        PointF[] core =
        {
            new(x, y - cOut),
            new(x + cIn, y - cIn),
            new(x + cOut, y),
            new(x + cIn, y + cIn),
            new(x, y + cOut),
            new(x - cIn, y + cIn),
            new(x - cOut, y),
            new(x - cIn, y - cIn),
        };
        using var coreBrush = new SolidBrush(Color.FromArgb(255, 255, 254, 236));
        g.FillPolygon(coreBrush, core);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _timer.Stop();
        if (_desktopSwitchHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_desktopSwitchHook);
            _desktopSwitchHook = IntPtr.Zero;
        }
        if (IsHandleCreated)
        {
            NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_TOGGLE);
            NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_EXIT);
        }
        _cursorHider.Restore();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (_desktopSwitchHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_desktopSwitchHook);
                _desktopSwitchHook = IntPtr.Zero;
            }
            _timer.Dispose();
            _frameBuffer?.Dispose();
        }
        base.Dispose(disposing);
    }
}
