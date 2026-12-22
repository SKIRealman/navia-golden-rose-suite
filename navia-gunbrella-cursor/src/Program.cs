using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace NaviaGunbrellaCursor;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        // Always restore system cursors on process exit or unhandled crash.
        AppDomain.CurrentDomain.ProcessExit += (_, _) => CursorHider.RestoreSystemCursorsForce();
        AppDomain.CurrentDomain.UnhandledException += (_, _) => CursorHider.RestoreSystemCursorsForce();
        Application.ThreadException += (_, e) =>
        {
            CursorHider.RestoreSystemCursorsForce();
            MessageBox.Show(e.Exception.Message, "Navia Gunbrella Cursor Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };

        string spritesDir = Path.Combine(AppContext.BaseDirectory, "sprites");
        if (!Directory.Exists(spritesDir))
        {
            // Fallback for running straight from repo layout.
            string devDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "assets", "sprites"));
            if (Directory.Exists(devDir)) spritesDir = devDir;
        }

        if (args.Length >= 2 && args[0] == "--test-render")
        {
            return RunTestRender(spritesDir, args[1]);
        }

        using var mutex = new Mutex(true, "Global\\NaviaGunbrellaCursor_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            return 0;
        }

        if (!Directory.Exists(spritesDir))
        {
            MessageBox.Show(
                $"Could not find sprites directory:\n{spritesDir}",
                "Navia Gunbrella Cursor",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }

        var config = AppConfig.Load();
        var assets = SpriteAssets.Load(spritesDir);
        var controller = new TrayController(config, assets);
        Application.Run(controller);
        return 0;
    }

    private static int RunTestRender(string spritesDir, string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        using var assets = SpriteAssets.Load(spritesDir);
        var physics = new PhysicsEngine();

        // Render a 4-panel contact sheet showing idle, swing-left, swing-right+click, and extreme swing
        // on BOTH light and dark backgrounds, plus a zoomed grip-pivot verification strip.
        int cellW = 360;
        int cellH = 380;
        int cols = Math.Max(4, assets.ChibiFrames.Count);
        int rows = 3;

        using var sheet = new Bitmap(cellW * cols, cellH * rows, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(sheet))
        {
            for (int r = 0; r < 2; r++)
            {
                Color bg = r == 0 ? Color.FromArgb(245, 246, 250) : Color.FromArgb(28, 30, 38);
                for (int c = 0; c < cols; c++)
                {
                    int ox = c * cellW;
                    int oy = r * cellH;
                    using var bgBrush = new SolidBrush(bg);
                    g.FillRectangle(bgBrush, ox, oy, cellW, cellH);

                    float angle = c switch
                    {
                        0 => 0f,
                        1 => 0.48f,   // swinging left (+clockwise)
                        2 => -0.45f,  // swinging right
                        _ => 0.87f    // +50 deg extreme swing check
                    };
                    float recoil = (c == 2) ? 0.9f : 0f;
                    float drawScale = (r == 1 && c == 3) ? 1.0f : 1.35f;
                    physics.ForcePose(angle, recoil, c % assets.ChibiFrames.Count, c == 1 ? 1.0f : 0.2f);

                    var particles = new List<SparkleParticle>();
                    float shotGlow = 0f;
                    if (c == 2)
                    {
                        shotGlow = 0.85f;
                        const float barrelRad = -MathF.PI * 0.75f;
                        particles.Add(new SparkleParticle { Kind = ShotParticleKind.MuzzleStar, X = ox + 114, Y = oy + 78, Size = 22, Rotation = 0.15f, Life = 0.03f, MaxLife = 0.16f, FillColor = Color.FromArgb(255, 224, 72) });
                        particles.Add(new SparkleParticle { Kind = ShotParticleKind.Ring, X = ox + 110, Y = oy + 74, Size = 22, Life = 0.06f, MaxLife = 0.22f, FillColor = Color.FromArgb(255, 214, 64) });
                        float[] spreads = { -0.45f, -0.22f, 0.0f, +0.20f, +0.44f };
                        for (int k = 0; k < spreads.Length; k++)
                        {
                            float ang = barrelRad + spreads[k];
                            particles.Add(new SparkleParticle
                            {
                                Kind = ShotParticleKind.ShotRay,
                                X = ox + 118 + MathF.Cos(ang) * 20f,
                                Y = oy + 82 + MathF.Sin(ang) * 20f,
                                Size = 5.2f,
                                Length = 26f + (k % 2) * 8f,
                                Rotation = ang,
                                Life = 0.04f,
                                MaxLife = 0.20f,
                                FillColor = (k % 2 == 0) ? Color.FromArgb(255, 232, 92) : Color.FromArgb(255, 252, 224)
                            });
                        }
                        particles.Add(new SparkleParticle { Kind = ShotParticleKind.Shard, X = ox + 84, Y = oy + 52, Size = 9.5f, Rotation = 0.4f, Life = 0.05f, MaxLife = 0.30f, FillColor = Color.FromArgb(255, 216, 62) });
                        particles.Add(new SparkleParticle { Kind = ShotParticleKind.Shard, X = ox + 104, Y = oy + 36, Size = 8f, Rotation = -0.3f, Life = 0.05f, MaxLife = 0.30f, FillColor = Color.FromArgb(140, 210, 255) });
                        particles.Add(new SparkleParticle { Kind = ShotParticleKind.Shard, X = ox + 74, Y = oy + 74, Size = 8.5f, Rotation = 0.9f, Life = 0.05f, MaxLife = 0.30f, FillColor = Color.FromArgb(255, 246, 184) });
                    }

                    bool showDebug = (c == 0 && r == 0);
                    OverlayForm.RenderScene(g, ox + 118, oy + 82, drawScale, physics, assets, particles, twinkleTime: 0.4f, shotGlowAlpha: shotGlow, drawDebugPivots: showDebug);

                    using var labelBrush = new SolidBrush(r == 0 ? Color.FromArgb(60, 60, 70) : Color.FromArgb(220, 225, 235));
                    using var font = new Font("Segoe UI", 10f, FontStyle.Bold);
                    string label = $"F{(c % assets.ChibiFrames.Count) + 1} | {angle * 180f / MathF.PI:+0;-0;0}° | {drawScale:0.00}x{(recoil > 0 ? " | Click" : "")}";
                    g.DrawString(label, font, labelBrush, ox + 12, oy + cellH - 26);
                }
            }

            // Row 3: 2.6x zoomed close-up centered on the J-hook handle & both fists at 0, +35, -35, and -50 deg!
            float[] zoomAngles = { 0f, 0.61f, -0.61f, -0.87f };
            for (int c = 0; c < cols; c++)
            {
                int ox = c * cellW;
                int oy = 2 * cellH;
                using var bgBrush = new SolidBrush(c % 2 == 0 ? Color.FromArgb(238, 240, 246) : Color.FromArgb(36, 38, 48));
                g.FillRectangle(bgBrush, ox, oy, cellW, cellH);

                var state = g.Save();
                g.SetClip(new Rectangle(ox, oy, cellW, cellH));
                physics.ForcePose(zoomAngles[c % zoomAngles.Length], 0f, c % assets.ChibiFrames.Count, 0.5f);
                // Place gunbrella handle near center of the zoomed tile.
                float zoomScale = 2.6f;
                float gunW = assets.BaseGunbrellaDrawWidth * zoomScale;
                float gunH = gunW * (assets.Gunbrella.Height / (float)assets.Gunbrella.Width);
                float gripDx = (assets.GunbrellaMeta.HandleGripX - assets.GunbrellaMeta.TipX) * gunW;
                float gripDy = (assets.GunbrellaMeta.HandleGripY - assets.GunbrellaMeta.TipY) * gunH;
                OverlayForm.RenderScene(g, ox + cellW * 0.48f - gripDx, oy + cellH * 0.56f - gripDy, zoomScale, physics, assets, null, twinkleTime: 0.4f, shotGlowAlpha: 0f, drawDebugPivots: c == 0);
                g.Restore(state);

                using var labelBrush = new SolidBrush(c % 2 == 0 ? Color.FromArgb(40, 40, 50) : Color.FromArgb(225, 230, 240));
                using var font = new Font("Segoe UI", 10f, FontStyle.Bold);
                g.DrawString($"Zoom Grip | {zoomAngles[c % zoomAngles.Length] * 180f / MathF.PI:+0;-0;0}°", font, labelBrush, ox + 12, oy + cellH - 26);
            }
        }

        // Verify 100% invisible blank HCURSOR creation (so Navia's gunbrella shine star is the sole pointer).
        bool blankOk = CursorHider.VerifyBlankCursorCreation(out string blankReport);
        Console.WriteLine($"Invisible Blank Cursor check: ok={blankOk} | {blankReport} | HasUiAccess={NativeMethods.HasUiAccessPrivilege()} | InputDesktopAccessible={NativeMethods.IsInputDesktopAccessible()}");
        if (!blankOk) return 2;

        // Physics momentum check: simulate a brisk 260px right flick over 0.16s, then stop and track rebound peaks!
        {
            var sim = new PhysicsEngine();
            sim.Reset(500f, 500f);
            float maxPosDeg = 0f, minNegDeg = 0f;
            float cx = 500f;
            for (int step = 0; step < 120; step++)
            {
                if (step < 10) cx += 26f;
                sim.Update(cx, 500f, 1f / 60f, SwingFeel.Normal, assets.ChibiFrames.Count);
                float deg = sim.AngleRad * (180f / MathF.PI);
                if (deg > maxPosDeg) maxPosDeg = deg;
                if (deg < minNegDeg) minNegDeg = deg;
            }
            Console.WriteLine($"Physics Normal flick check: peakSwing={maxPosDeg:+0.0}° | rebound={minNegDeg:+0.0}°");
        }

        string outPath = Path.Combine(outputDir, "preview_sheet.png");
        sheet.Save(outPath, ImageFormat.Png);
        Console.WriteLine($"Saved preview: {outPath}");
        return 0;
    }
}
