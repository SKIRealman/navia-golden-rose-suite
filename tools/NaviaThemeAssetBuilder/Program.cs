using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

namespace NaviaThemeAssetBuilder;

internal static class Program
{
    private static string ResolveThemeRoot()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8; i++)
        {
            string candidate = Path.Combine(dir, "navia-taskbar-theme");
            if (Directory.Exists(candidate)) return candidate;
            string? parent = Directory.GetParent(dir)?.FullName;
            if (string.IsNullOrEmpty(parent)) break;
            dir = parent;
        }
        return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "navia-taskbar-theme"));
    }

    private static int Main(string[] args)
    {
        string themeRoot = args.Length > 0 && !string.IsNullOrWhiteSpace(args[0])
            ? Path.GetFullPath(args[0])
            : ResolveThemeRoot();
        string assetsDir = Path.Combine(themeRoot, "assets");
        Directory.CreateDirectory(assetsDir);

        // 1. Render Blooming Navia Golden Rose Start Button Emblems (128x128: Normal, Hover, Pressed)
        using var roseNormal = RenderGoldenRoseStartEmblem(state: 0);
        using var roseHover = RenderGoldenRoseStartEmblem(state: 1);
        using var rosePressed = RenderGoldenRoseStartEmblem(state: 2);

        roseNormal.Save(Path.Combine(assetsDir, "navia_start_rose_normal.png"), ImageFormat.Png);
        roseHover.Save(Path.Combine(assetsDir, "navia_start_rose_hover.png"), ImageFormat.Png);
        rosePressed.Save(Path.Combine(assetsDir, "navia_start_rose_pressed.png"), ImageFormat.Png);

        // 2. Render Lush Navia Golden Rose Velvet-Gold Taskbar Backdrop (1920x64)
        using var taskbarBg = RenderGoldenRoseTaskbarBackdrop(1920, 64);
        taskbarBg.Save(Path.Combine(assetsDir, "navia_taskbar_bg.png"), ImageFormat.Png);

        // 3. Render Matching Navia Golden Rose Start Menu Backdrop (760x780) & System Tray Overflow Backdrop (380x260)
        using var startBg = RenderGoldenRoseStartBackdrop(760, 780);
        startBg.Save(Path.Combine(assetsDir, "navia_start_bg.png"), ImageFormat.Png);

        using var overflowBg = RenderGoldenRoseOverflowBackdrop(380, 260);
        overflowBg.Save(Path.Combine(assetsDir, "navia_overflow_bg.png"), ImageFormat.Png);

        // 4. Render Full Cohesive Preview Mockup (Start Menu + Companion + Hover Tab + Taskbar!)
        using var preview = RenderFullGoldenRosePreview(roseNormal, roseHover, rosePressed, taskbarBg, startBg);
        string previewThemePath = Path.Combine(assetsDir, "navia_golden_rose_preview.png");
        preview.Save(previewThemePath, ImageFormat.Png);

        Console.WriteLine($"Saved Golden Rose assets to {assetsDir}");
        Console.WriteLine($"Saved Golden Rose full preview to {previewThemePath}");
        return 0;
    }

    /// <summary>
    /// Draws a stylized layered Navia Golden Rose blossom (used on Start emblem, taskbar wings, and Start Menu watermark!).
    /// </summary>
    private static void DrawGoldenRoseBlossom(Graphics g, float cx, float cy, float radius, float alphaScale, bool highDetail)
    {
        int A(int a) => Math.Clamp((int)(a * alphaScale), 0, 255);
        var saved = g.Save();
        g.TranslateTransform(cx, cy);

        // 1. Subtle 5 golden-bronze outer sepal leaves peeking behind the rose
        for (int i = 0; i < 5; i++)
        {
            var st = g.Save();
            g.RotateTransform(i * 72f + 18f);
            using var leaf = new GraphicsPath();
            leaf.AddBezier(
                new PointF(0, -radius * 0.45f),
                new PointF(radius * 0.30f, -radius * 0.72f),
                new PointF(radius * 0.18f, -radius * 0.98f),
                new PointF(0, -radius * 1.06f));
            leaf.AddBezier(
                new PointF(0, -radius * 1.06f),
                new PointF(-radius * 0.18f, -radius * 0.98f),
                new PointF(-radius * 0.30f, -radius * 0.72f),
                new PointF(0, -radius * 0.45f));
            using var leafBrush = new SolidBrush(Color.FromArgb(A(215), 166, 114, 34));
            using var leafPen = new Pen(Color.FromArgb(A(225), 54, 32, 10), Math.Max(1.0f, radius * 0.045f));
            g.FillPath(leafBrush, leaf);
            if (highDetail) g.DrawPath(leafPen, leaf);
            g.Restore(st);
        }

        // 2. Outer ring: 5 broad sculpted golden-amber rose petals
        for (int i = 0; i < 5; i++)
        {
            var st = g.Save();
            g.RotateTransform(i * 72f - 18f);
            using var petal = new GraphicsPath();
            petal.AddBezier(
                new PointF(0, -radius * 0.10f),
                new PointF(radius * 0.54f, -radius * 0.34f),
                new PointF(radius * 0.56f, -radius * 0.88f),
                new PointF(0, -radius * 0.92f));
            petal.AddBezier(
                new PointF(0, -radius * 0.92f),
                new PointF(-radius * 0.56f, -radius * 0.88f),
                new PointF(-radius * 0.54f, -radius * 0.34f),
                new PointF(0, -radius * 0.10f));
            using var pBrush = new LinearGradientBrush(
                new PointF(0, -radius * 0.95f), new PointF(0, 0),
                Color.FromArgb(A(255), 255, 224, 118),
                Color.FromArgb(A(255), 192, 126, 28));
            using var pPen = new Pen(Color.FromArgb(A(235), 76, 44, 12), Math.Max(1.0f, radius * 0.045f));
            g.FillPath(pBrush, petal);
            g.DrawPath(pPen, petal);
            g.Restore(st);
        }

        // 3. Middle ring: 5 lush warm sunlit-gold curled petals offset by 36°
        for (int i = 0; i < 5; i++)
        {
            var st = g.Save();
            g.RotateTransform(i * 72f + 18f);
            using var petal = new GraphicsPath();
            petal.AddBezier(
                new PointF(0, -radius * 0.05f),
                new PointF(radius * 0.42f, -radius * 0.24f),
                new PointF(radius * 0.44f, -radius * 0.66f),
                new PointF(0, -radius * 0.70f));
            petal.AddBezier(
                new PointF(0, -radius * 0.70f),
                new PointF(-radius * 0.44f, -radius * 0.66f),
                new PointF(-radius * 0.42f, -radius * 0.24f),
                new PointF(0, -radius * 0.05f));
            using var pBrush = new LinearGradientBrush(
                new PointF(0, -radius * 0.72f), new PointF(0, 0),
                Color.FromArgb(A(255), 255, 238, 156),
                Color.FromArgb(A(255), 216, 152, 42));
            using var pPen = new Pen(Color.FromArgb(A(235), 92, 54, 14), Math.Max(1.0f, radius * 0.042f));
            g.FillPath(pBrush, petal);
            g.DrawPath(pPen, petal);
            g.Restore(st);
        }

        // 4. Inner swirling champagne-gold rosebud petals
        for (int i = 0; i < 4; i++)
        {
            var st = g.Save();
            g.RotateTransform(i * 90f + 10f);
            using var bud = new GraphicsPath();
            bud.AddBezier(
                new PointF(-radius * 0.14f, 0),
                new PointF(radius * 0.26f, -radius * 0.16f),
                new PointF(radius * 0.28f, -radius * 0.44f),
                new PointF(-radius * 0.08f, -radius * 0.44f));
            bud.AddBezier(
                new PointF(-radius * 0.08f, -radius * 0.44f),
                new PointF(-radius * 0.28f, -radius * 0.36f),
                new PointF(-radius * 0.24f, -radius * 0.10f),
                new PointF(-radius * 0.14f, 0));
            using var bBrush = new LinearGradientBrush(
                new PointF(0, -radius * 0.46f), new PointF(0, 0),
                Color.FromArgb(A(255), 255, 249, 206),
                Color.FromArgb(A(255), 232, 174, 58));
            using var bPen = new Pen(Color.FromArgb(A(235), 112, 68, 18), Math.Max(0.9f, radius * 0.038f));
            g.FillPath(bBrush, bud);
            g.DrawPath(bPen, bud);
            g.Restore(st);
        }

        // 5. Luminous golden center swirl + tiny Fontaine sapphire jewel heart (when highDetail)
        float coreR = radius * 0.18f;
        using (var coreBrush = new SolidBrush(Color.FromArgb(A(255), 255, 248, 204)))
        using (var corePen = new Pen(Color.FromArgb(A(220), 130, 82, 22), Math.Max(0.9f, radius * 0.036f)))
        {
            g.FillEllipse(coreBrush, -coreR, -coreR, coreR * 2, coreR * 2);
            g.DrawEllipse(corePen, -coreR, -coreR, coreR * 2, coreR * 2);
        }
        if (highDetail)
        {
            // Tiny faceted Fontaine sapphire diamond accent right in the rose heart!
            float gR = radius * 0.15f;
            PointF[] gem = { new(0, -gR), new(gR * 0.72f, 0), new(0, gR), new(-gR * 0.72f, 0) };
            using var gBrush = new LinearGradientBrush(new PointF(0, -gR), new PointF(0, gR),
                Color.FromArgb(A(255), 140, 220, 255), Color.FromArgb(A(255), 38, 110, 232));
            using var gPen = new Pen(Color.FromArgb(A(255), 255, 238, 168), Math.Max(1.0f, radius * 0.04f));
            g.FillPolygon(gBrush, gem);
            g.DrawPolygon(gPen, gem);
        }

        g.Restore(saved);
    }

    private static Bitmap RenderGoldenRoseStartEmblem(int state)
    {
        const int size = 128;
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;

        float cx = size * 0.5f, cy = size * 0.5f;
        float sc = state == 2 ? 0.93f : 1.0f;
        g.TranslateTransform(cx, cy);
        g.ScaleTransform(sc, sc);

        // Warm golden aura halo on Hover
        if (state == 1)
        {
            using var ap = new GraphicsPath();
            ap.AddEllipse(-61, -61, 122, 122);
            using var ab = new PathGradientBrush(ap)
            {
                CenterColor = Color.FromArgb(175, 255, 220, 96),
                SurroundColors = new[] { Color.FromArgb(0, 255, 190, 48) }
            };
            g.FillEllipse(ab, -61, -61, 122, 122);
        }

        // Rich warm velvet espresso-bronze medallion backdrop
        float r = 49f;
        using (var mp = new GraphicsPath())
        {
            mp.AddEllipse(-r, -r, r * 2, r * 2);
            using var mb = new PathGradientBrush(mp)
            {
                CenterPoint = new PointF(-6, -8),
                CenterColor = state == 1
                    ? Color.FromArgb(255, 92, 62, 24)
                    : state == 2
                        ? Color.FromArgb(255, 42, 27, 12)
                        : Color.FromArgb(255, 66, 44, 18),
                SurroundColors = new[] { Color.FromArgb(255, 28, 18, 9) }
            };
            g.FillEllipse(mb, -r, -r, r * 2, r * 2);
        }

        // Metallic champagne-gold Victorian double ring
        using (var rimBrush = new LinearGradientBrush(new PointF(-r, -r), new PointF(r, r),
            state == 1 ? Color.FromArgb(255, 255, 248, 192) : Color.FromArgb(255, 255, 232, 144),
            Color.FromArgb(255, 186, 124, 30)))
        using (var darkPen = new Pen(Color.FromArgb(235, 30, 18, 8), 6.8f))
        using (var goldPen = new Pen(rimBrush, 4.4f))
        using (var fineInner = new Pen(Color.FromArgb(165, 255, 224, 118), 1.4f))
        {
            g.DrawEllipse(darkPen, -r, -r, r * 2, r * 2);
            g.DrawEllipse(goldPen, -r, -r, r * 2, r * 2);
            g.DrawEllipse(fineInner, -(r - 5f), -(r - 5f), (r - 5f) * 2, (r - 5f) * 2);
        }

        // Blooming Navia Golden Rose right at the center!
        DrawGoldenRoseBlossom(g, 0, 0, radius: 39f, alphaScale: 1.0f, highDetail: true);

        // 4 tiny sparkling 4-point golden stars around the compass rim on hover
        if (state == 1)
        {
            using var starBrush = new SolidBrush(Color.FromArgb(235, 255, 250, 210));
            for (int i = 0; i < 4; i++)
            {
                float ang = i * (MathF.PI / 2f) + MathF.PI / 4f;
                float sx = MathF.Cos(ang) * 41f;
                float sy = MathF.Sin(ang) * 41f;
                DrawTinyStar(g, sx, sy, 4.8f, starBrush);
            }
        }

        return bmp;
    }

    /// <summary>
    /// Renders a warm, luxurious Navia Golden Rose velvet-gold silk taskbar backdrop (1920x64)
    /// with sunlit amber-gold center bloom, delicate Art-Nouveau golden filigree wings, and soft blooming roses on the ends!
    /// </summary>
    private static Bitmap RenderGoldenRoseTaskbarBackdrop(int w, int h)
    {
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.CompositingQuality = CompositingQuality.HighQuality;

        // 1. Rich warm velvet-bronze to sunlit honey-gold horizontal satin gradient (translucent alpha ~232 so acrylic still breathes!)
        using (var hGrad = new LinearGradientBrush(new Point(0, 0), new Point(w, 0),
            Color.FromArgb(236, 36, 24, 12), Color.FromArgb(236, 36, 24, 12)))
        {
            var cb = new ColorBlend
            {
                Positions = new[] { 0.0f, 0.18f, 0.50f, 0.82f, 1.0f },
                Colors = new[]
                {
                    Color.FromArgb(236, 36, 23, 11),  // Warm velvet dark espresso-gold ends
                    Color.FromArgb(236, 56, 37, 15),  // Rich antique amber-bronze
                    Color.FromArgb(238, 76, 51, 18),  // Warm sunlit golden-rose center bloom!
                    Color.FromArgb(236, 56, 37, 15),
                    Color.FromArgb(236, 36, 23, 11)
                }
            };
            hGrad.InterpolationColors = cb;
            g.FillRectangle(hGrad, 0, 0, w, h);
        }

        // 2. Vertical satin top sheen (warm sunlit gold along the top third fading down into deeper velvet!)
        using (var vSheen = new LinearGradientBrush(new Point(0, 0), new Point(0, h),
            Color.FromArgb(62, 255, 218, 108), Color.FromArgb(0, 20, 12, 4)))
        {
            g.FillRectangle(vSheen, 0, 0, w, h);
        }

        // 3. Soft center golden-rose radial glow behind the centered taskbar app icons
        using (var gp = new GraphicsPath())
        {
            gp.AddEllipse(w * 0.25f, -h * 0.6f, w * 0.50f, h * 2.1f);
            using var pb = new PathGradientBrush(gp)
            {
                CenterColor = Color.FromArgb(52, 255, 212, 88),
                SurroundColors = new[] { Color.FromArgb(0, 255, 190, 50) }
            };
            g.FillPath(pb, gp);
        }

        // 4. Delicate Art-Nouveau golden filigree scrolls + soft embossed golden roses on the left & right wings (zero clutter under centered icons!)
        DrawGoldenRoseBlossom(g, 42f, h * 0.56f, radius: 34f, alphaScale: 0.42f, highDetail: false);
        DrawGoldenRoseBlossom(g, 92f, h * 0.72f, radius: 18f, alphaScale: 0.30f, highDetail: false);
        DrawGoldenRoseBlossom(g, w - 265f, h * 0.60f, radius: 28f, alphaScale: 0.26f, highDetail: false);

        using (var filiPen = new Pen(Color.FromArgb(115, 248, 214, 112), 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        using (var finePen = new Pen(Color.FromArgb(70, 255, 236, 164), 1.0f))
        {
            // Left filigree vine flowing softly rightward
            g.DrawBezier(filiPen, 76, h * 0.52f, 145, h * 0.16f, 225, h * 0.86f, 320, h * 0.38f);
            g.DrawBezier(finePen, 95, h * 0.64f, 175, h * 0.82f, 260, h * 0.20f, 380, h * 0.52f);
            // Right delicate accent wave before system tray
            g.DrawBezier(filiPen, w - 310, h * 0.40f, w - 385, h * 0.84f, w - 460, h * 0.18f, w - 545, h * 0.50f);
        }

        // Tiny subtle sunlit Geo diamond sparkles along the velvet silk
        using (var sparkBrush = new SolidBrush(Color.FromArgb(140, 255, 236, 154)))
        {
            float[,] pts = { { 155, 18, 4.2f }, { 242, 42, 3.4f }, { 340, 22, 3.8f }, { w - 335, 20, 4.0f }, { w - 425, 42, 3.2f }, { w - 510, 24, 3.5f } };
            for (int i = 0; i < pts.GetLength(0); i++)
                DrawTinyStar(g, pts[i, 0], pts[i, 1], pts[i, 2], sparkBrush);
        }

        // 5. Crisp subtle gold bottom-inner highlight + luminous champagne-gold top hairline
        using (var topGrad = new LinearGradientBrush(new Point(0, 0), new Point(w, 0),
            Color.FromArgb(200, 212, 152, 48), Color.FromArgb(255, 255, 238, 154)))
        {
            var cb = new ColorBlend
            {
                Positions = new[] { 0f, 0.25f, 0.50f, 0.75f, 1f },
                Colors = new[]
                {
                    Color.FromArgb(190, 208, 148, 44),
                    Color.FromArgb(255, 248, 210, 102),
                    Color.FromArgb(255, 255, 246, 186),
                    Color.FromArgb(255, 248, 210, 102),
                    Color.FromArgb(190, 208, 148, 44)
                }
            };
            topGrad.InterpolationColors = cb;
            using var topPen = new Pen(topGrad, 2.0f);
            g.DrawLine(topPen, 0, 1, w, 1);
        }

        return bmp;
    }

    /// <summary>
    /// Renders a cohesive Navia Golden Rose Start Menu backdrop (760x780):
    /// Rich warm velvet espresso-gold glass, sunlit amber top glow, ornate Fontaine golden corner filigree,
    /// and a delicate embossed blooming Golden Rose watermark in the bottom-right so all app icons stay 100% readable!
    /// </summary>
    private static Bitmap RenderGoldenRoseStartBackdrop(int w, int h)
    {
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.CompositingQuality = CompositingQuality.HighQuality;

        // 1. Warm velvet espresso-bronze to sunlit amber-gold vertical gradient
        using (var bg = new LinearGradientBrush(new Point(0, 0), new Point(w, h),
            Color.FromArgb(244, 52, 35, 15), Color.FromArgb(248, 28, 19, 10)))
        {
            var cb = new ColorBlend
            {
                Positions = new[] { 0.0f, 0.35f, 0.75f, 1.0f },
                Colors = new[]
                {
                    Color.FromArgb(244, 62, 42, 17), // Sunlit warm gold-bronze top
                    Color.FromArgb(246, 42, 28, 13), // Velvet bronze-brown middle
                    Color.FromArgb(247, 32, 21, 10), // Deep warm velvet lower body
                    Color.FromArgb(248, 44, 30, 13)  // Subtle warm golden glow near footer
                }
            };
            bg.InterpolationColors = cb;
            g.FillRectangle(bg, 0, 0, w, h);
        }

        // 2. Soft sunlit Golden Rose corner glow (top-left & bottom-right)
        void RadialGlow(float x, float y, float r, Color c)
        {
            using var p = new GraphicsPath();
            p.AddEllipse(x - r, y - r, r * 2, r * 2);
            using var b = new PathGradientBrush(p) { CenterColor = c, SurroundColors = new[] { Color.FromArgb(0, c) } };
            g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
        }
        RadialGlow(w * 0.20f, h * 0.08f, 340f, Color.FromArgb(56, 255, 210, 92));
        RadialGlow(w * 0.88f, h * 0.84f, 320f, Color.FromArgb(52, 245, 194, 72));
        RadialGlow(w * 0.12f, h * 0.88f, 220f, Color.FromArgb(24, 96, 178, 255)); // Tiny Fontaine sapphire whisper!

        // 3. Delicate embossed Golden Rose cluster watermark in the bottom-right corner (never fights text readability!)
        DrawGoldenRoseBlossom(g, w - 92f, h - 104f, radius: 112f, alphaScale: 0.22f, highDetail: false);
        DrawGoldenRoseBlossom(g, w - 196f, h - 54f, radius: 52f, alphaScale: 0.18f, highDetail: false);
        DrawGoldenRoseBlossom(g, 56f, 56f, radius: 48f, alphaScale: 0.14f, highDetail: false);

        // 4. Ornate Art-Nouveau golden corner filigree brackets & inner champagne pinstripe frame
        using (var framePen = new Pen(Color.FromArgb(80, 248, 212, 108), 1.3f))
        using (var cornerPen = new Pen(Color.FromArgb(165, 255, 226, 128), 2.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            using var innerRect = RoundedRect(10, 10, w - 20, h - 20, 14);
            g.DrawPath(framePen, innerRect);

            // Elegant top-left & top-right golden corner flourishes
            g.DrawBezier(cornerPen, 16, 56, 16, 22, 22, 16, 56, 16);
            g.DrawBezier(cornerPen, w - 16, 56, w - 16, 22, w - 22, 16, w - 56, 16);
            g.DrawBezier(cornerPen, 16, h - 56, 16, h - 22, 22, h - 16, 56, h - 16);
            g.DrawBezier(cornerPen, w - 16, h - 56, w - 16, h - 22, w - 22, h - 16, w - 56, h - 16);
        }

        // Subtle golden sparkles near corners
        using (var sp = new SolidBrush(Color.FromArgb(140, 255, 240, 174)))
        {
            DrawTinyStar(g, 42, 42, 5.0f, sp);
            DrawTinyStar(g, w - 42, 42, 5.0f, sp);
            DrawTinyStar(g, w - 168, h - 148, 4.5f, sp);
            DrawTinyStar(g, w - 58, h - 210, 3.8f, sp);
        }

        return bmp;
    }

    /// <summary>
    /// Renders a matching compact Navia Golden Rose Velvet-Gold Silk backdrop (380x260)
    /// for the Windows 11 System Tray Hidden Icons Overflow popup (^), complete with delicate
    /// golden corner filigree and an embossed Golden Rose watermark in the bottom-right corner!
    /// </summary>
    private static Bitmap RenderGoldenRoseOverflowBackdrop(int w, int h)
    {
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.CompositingQuality = CompositingQuality.HighQuality;

        using (var bg = new LinearGradientBrush(new Point(0, 0), new Point(w, h),
            Color.FromArgb(246, 60, 41, 16), Color.FromArgb(248, 30, 20, 10)))
        {
            var cb = new ColorBlend
            {
                Positions = new[] { 0.0f, 0.45f, 1.0f },
                Colors = new[]
                {
                    Color.FromArgb(246, 64, 44, 17), // Sunlit warm gold-bronze top-left
                    Color.FromArgb(247, 42, 28, 12), // Warm espresso-gold velvet center
                    Color.FromArgb(248, 34, 22, 10)  // Deep velvet gold bottom-right
                }
            };
            bg.InterpolationColors = cb;
            g.FillRectangle(bg, 0, 0, w, h);
        }

        // Soft warm golden radiance in bottom-right & top-left
        void RadialGlow(float x, float y, float r, Color c)
        {
            using var p = new GraphicsPath();
            p.AddEllipse(x - r, y - r, r * 2, r * 2);
            using var b = new PathGradientBrush(p) { CenterColor = c, SurroundColors = new[] { Color.FromArgb(0, c) } };
            g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
        }
        RadialGlow(w * 0.84f, h * 0.82f, 150f, Color.FromArgb(65, 255, 208, 86));
        RadialGlow(w * 0.16f, h * 0.18f, 130f, Color.FromArgb(46, 255, 214, 98));

        // Delicate embossed Golden Rose cluster in bottom-right (keeps all tray icons super legible!)
        DrawGoldenRoseBlossom(g, w - 46f, h - 44f, radius: 58f, alphaScale: 0.30f, highDetail: false);
        DrawGoldenRoseBlossom(g, w - 102f, h - 22f, radius: 26f, alphaScale: 0.24f, highDetail: false);

        // Delicate inner champagne hairline & Art-Nouveau corner flourishes
        using (var innerPen = new Pen(Color.FromArgb(88, 248, 214, 112), 1.2f))
        using (var cornerPen = new Pen(Color.FromArgb(180, 255, 228, 132), 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            using var innerRect = RoundedRect(7, 7, w - 14, h - 14, 11);
            g.DrawPath(innerPen, innerRect);

            g.DrawBezier(cornerPen, 11, 36, 11, 14, 14, 11, 36, 11);
            g.DrawBezier(cornerPen, w - 11, 36, w - 11, 14, w - 14, 11, w - 36, 11);
            g.DrawBezier(cornerPen, 11, h - 36, 11, h - 14, 14, h - 11, 36, h - 11);
            g.DrawBezier(cornerPen, w - 11, h - 36, w - 11, h - 14, w - 14, h - 11, w - 36, h - 11);
        }

        // Tiny golden Geo sparkles
        using (var sp = new SolidBrush(Color.FromArgb(165, 255, 242, 178)))
        {
            DrawTinyStar(g, 28, 26, 4.2f, sp);
            DrawTinyStar(g, w - 28, 26, 4.0f, sp);
            DrawTinyStar(g, w - 98, h - 68, 3.8f, sp);
            DrawTinyStar(g, 34, h - 26, 3.4f, sp);
        }

        return bmp;
    }

    private static Bitmap RenderFullGoldenRosePreview(Bitmap roseN, Bitmap roseH, Bitmap roseP, Bitmap taskbarBg, Bitmap startBg)
    {
        const int W = 1520, H = 740;
        var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        // Warm dark Fontaine evening desktop backdrop
        using (var bg = new LinearGradientBrush(new Point(0, 0), new Point(W, H),
            Color.FromArgb(255, 22, 16, 12), Color.FromArgb(255, 34, 26, 22)))
        {
            g.FillRectangle(bg, 0, 0, W, H);
        }

        // Header
        using (var titleFont = new Font("Segoe UI", 18f, FontStyle.Bold))
        using (var subFont = new Font("Segoe UI", 10.5f))
        using (var goldText = new SolidBrush(Color.FromArgb(255, 255, 232, 148)))
        using (var creamText = new SolidBrush(Color.FromArgb(220, 248, 236, 206)))
        {
            g.DrawString("Navia — Golden Rose (Spina di Rosula) Taskbar + Start Menu Suite", titleFont, goldText, 36, 22);
            g.DrawString("Warm Velvet-Gold Silk  •  Blooming Golden Rose Start Emblem & Watermark  •  Champagne-Gold Trim & Hover Glow", subFont, creamText, 38, 54);
        }

        // Left: Start Emblem states showcase
        {
            using var cardPath = RoundedRect(36, 98, 316, 122, 14);
            using var cardBg = new SolidBrush(Color.FromArgb(190, 44, 30, 14));
            using var cardPen = new Pen(Color.FromArgb(215, 248, 210, 102), 1.6f);
            g.FillPath(cardBg, cardPath);
            g.DrawPath(cardPen, cardPath);

            using var lblFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            using var lblBrush = new SolidBrush(Color.FromArgb(240, 255, 236, 168));
            g.DrawString("Blooming Golden Rose Start Emblem", lblFont, lblBrush, 52, 110);

            (Bitmap Img, string Tag)[] list = { (roseN, "Normal"), (roseH, "Hover"), (roseP, "Pressed") };
            for (int i = 0; i < 3; i++)
            {
                int ex = 60 + i * 96;
                g.DrawImage(list[i].Img, ex, 138, 56, 56);
                g.DrawString(list[i].Tag, new Font("Segoe UI", 8.5f), lblBrush, ex + 8, 196);
            }
        }

        // Center: Styled Navia Golden Rose Start Menu + Phone Companion panel preview!
        int smX = 408, smY = 98, smW = 520, smH = 556;
        using (var smClip = RoundedRect(smX, smY, smW, smH, 16))
        using (var smBorderBrush = new LinearGradientBrush(new Point(smX, smY), new Point(smX + smW, smY + smH),
            Color.FromArgb(255, 255, 242, 174), Color.FromArgb(255, 200, 140, 38)))
        using (var smPen = new Pen(smBorderBrush, 2.2f))
        {
            var st = g.Save();
            g.SetClip(smClip);
            g.DrawImage(startBg, smX, smY, smW, smH);
            g.Restore(st);
            g.DrawPath(smPen, smClip);
        }

        // Search pill + Pinned / Category UI inside Start Menu preview
        using (var srPath = RoundedRect(smX + 26, smY + 24, smW - 52, 36, 18))
        using (var srBg = new SolidBrush(Color.FromArgb(145, 28, 19, 10)))
        using (var srPen = new Pen(Color.FromArgb(190, 246, 206, 98), 1.3f))
        {
            g.FillPath(srBg, srPath);
            g.DrawPath(srPen, srPath);
            g.DrawString("🔍  Search apps, settings, and documents", new Font("Segoe UI", 9.5f),
                new SolidBrush(Color.FromArgb(215, 248, 232, 188)), smX + 42, smY + 33);
        }
        using (var secFont = new Font("Segoe UI", 10f, FontStyle.Bold))
        using (var goldHdr = new SolidBrush(Color.FromArgb(255, 255, 234, 156)))
        {
            g.DrawString("Pinned", secFont, goldHdr, smX + 32, smY + 82);
            // 6x2 pinned app tiles (one hovered in bright golden-rose!)
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 6; c++)
                {
                    int tx = smX + 32 + c * 78;
                    int ty = smY + 112 + r * 72;
                    bool hov = (r == 0 && c == 2);
                    using var tp = RoundedRect(tx, ty, 66, 60, 10);
                    using var tBg = new SolidBrush(hov ? Color.FromArgb(105, 246, 202, 84) : Color.FromArgb(52, 92, 62, 22));
                    using var tPen = new Pen(hov ? Color.FromArgb(245, 255, 234, 148) : Color.FromArgb(75, 240, 198, 92), 1.1f);
                    g.FillPath(tBg, tp);
                    g.DrawPath(tPen, tp);
                    using var ic = RoundedRect(tx + 20, ty + 14, 26, 26, 6);
                    using var icB = new SolidBrush(hov ? Color.FromArgb(255, 255, 232, 138) : Color.FromArgb(225, 236, 196, 98));
                    g.FillPath(icB, ic);
                }

            g.DrawString("All  (Categories)", secFont, goldHdr, smX + 32, smY + 280);
            for (int c = 0; c < 3; c++)
            {
                int cx = smX + 32 + c * 156;
                int cy = smY + 312;
                using var cp = RoundedRect(cx, cy, 144, 152, 12);
                using var cBg = new SolidBrush(Color.FromArgb(88, 66, 44, 18));
                using var cPen = new Pen(Color.FromArgb(130, 242, 200, 92), 1.2f);
                g.FillPath(cBg, cp);
                g.DrawPath(cPen, cp);
            }

            // Footer bar inside Start Menu
            using var ftLine = new Pen(Color.FromArgb(95, 244, 204, 96), 1f);
            g.DrawLine(ftLine, smX + 18, smY + smH - 54, smX + smW - 18, smY + smH - 54);
            g.DrawString("Spina di Rosula", new Font("Segoe UI", 9.5f, FontStyle.Bold), goldHdr, smX + 46, smY + smH - 36);
            g.DrawString("⏻", new Font("Segoe UI", 12f, FontStyle.Bold), goldHdr, smX + smW - 44, smY + smH - 38);
        }

        // Right of Start Menu: Matching Golden Rose Hover Preview Tab Card!
        int flyX = 966, flyY = 420, flyW = 340, flyH = 210;
        using (var fp = RoundedRect(flyX, flyY, flyW, flyH, 14))
        using (var fBg = new LinearGradientBrush(new Point(flyX, flyY), new Point(flyX, flyY + flyH),
            Color.FromArgb(242, 58, 39, 16), Color.FromArgb(246, 30, 20, 10)))
        using (var fPenBrush = new LinearGradientBrush(new Point(flyX, flyY), new Point(flyX + flyW, flyY + flyH),
            Color.FromArgb(255, 255, 242, 174), Color.FromArgb(255, 198, 138, 36)))
        using (var fPen = new Pen(fPenBrush, 2.0f))
        {
            g.FillPath(fBg, fp);
            g.DrawPath(fPen, fp);

            using var inner = RoundedRect(flyX + 10, flyY + 10, flyW - 20, flyH - 20, 10);
            using var iBg = new SolidBrush(Color.FromArgb(72, 245, 200, 82));
            using var iPen = new Pen(Color.FromArgb(215, 255, 232, 138), 1.3f);
            g.FillPath(iBg, inner);
            g.DrawPath(iPen, inner);

            g.DrawImage(roseN, flyX + 18, flyY + 18, 18, 18);
            g.DrawString("Hover Preview Tab Card", new Font("Segoe UI", 9.5f, FontStyle.Bold),
                new SolidBrush(Color.FromArgb(255, 255, 244, 212)), flyX + 42, flyY + 19);

            using var thumb = RoundedRect(flyX + 20, flyY + 46, flyW - 40, flyH - 66, 7);
            g.FillPath(new SolidBrush(Color.FromArgb(240, 26, 19, 12)), thumb);
            g.DrawPath(new Pen(Color.FromArgb(135, 244, 204, 96), 1f), thumb);
        }

        // Bottom: Full Golden Rose Velvet-Gold Taskbar!
        int tbY = H - 58, tbH = 58;
        g.DrawImage(taskbarBg, 0, tbY, W, tbH);

        // Taskbar icons on Golden Rose bar
        int startX = 568, btnY = tbY + 7, btnW = 48, btnH = 44, gap = 8;
        g.DrawImage(roseH, startX + 3, btnY + 1, 42, 42);

        string[] states = { "Running", "Running", "ActiveHover", "Attention", "Pinned", "Pinned" };
        for (int i = 0; i < states.Length; i++)
        {
            int bx = startX + (i + 1) * (btnW + gap);
            string st = states[i];
            if (st == "ActiveHover")
            {
                using var bp = RoundedRect(bx, btnY, btnW, btnH, 9);
                using var fill = new LinearGradientBrush(new Point(bx, btnY), new Point(bx, btnY + btnH),
                    Color.FromArgb(138, 248, 206, 92), Color.FromArgb(95, 92, 62, 22));
                g.FillPath(fill, bp);
                g.DrawPath(new Pen(Color.FromArgb(245, 255, 240, 168), 1.6f), bp);
            }
            else if (st == "Running")
            {
                using var bp = RoundedRect(bx, btnY, btnW, btnH, 9);
                g.FillPath(new SolidBrush(Color.FromArgb(72, 92, 62, 22)), bp);
                g.DrawPath(new Pen(Color.FromArgb(125, 244, 204, 96), 1.0f), bp);
            }
            else if (st == "Attention")
            {
                using var bp = RoundedRect(bx, btnY, btnW, btnH, 9);
                g.FillPath(new SolidBrush(Color.FromArgb(92, 255, 210, 74)), bp);
                g.DrawPath(new Pen(Color.FromArgb(230, 255, 236, 134), 1.2f), bp);
            }

            using var iconRect = RoundedRect(bx + 12, btnY + 8, 24, 24, 6);
            g.FillPath(new SolidBrush(Color.FromArgb(235, 255, 236, 174)), iconRect);

            // Golden Rose active bar (radiant champagne-gold!) + subtle sapphire attention / bronze running dot
            if (st == "ActiveHover")
            {
                using var ind = RoundedRect(bx + 11, btnY + btnH - 5, 26, 3.5f, 2f);
                using var ib = new LinearGradientBrush(new Point(bx + 11, 0), new Point(bx + 37, 0),
                    Color.FromArgb(255, 245, 198, 72), Color.FromArgb(255, 255, 248, 198));
                g.FillPath(ib, ind);
            }
            else if (st == "Running")
            {
                using var ind = RoundedRect(bx + 19, btnY + btnH - 5, 10, 3.0f, 1.5f);
                g.FillPath(new SolidBrush(Color.FromArgb(230, 238, 192, 84)), ind);
            }
            else if (st == "Attention")
            {
                using var ind = RoundedRect(bx + 15, btnY + btnH - 5, 18, 3.5f, 2f);
                g.FillPath(new SolidBrush(Color.FromArgb(255, 110, 196, 255)), ind);
            }
        }

        // System tray & champagne-gold clock
        using (var trayFont = new Font("Segoe UI", 9.5f, FontStyle.Bold))
        using (var goldClock = new SolidBrush(Color.FromArgb(255, 255, 232, 152)))
        {
            g.DrawString("^", new Font("Segoe UI", 11f, FontStyle.Bold), goldClock, W - 208, tbY + 19);
            g.DrawImage(roseN, W - 182, tbY + 17, 23, 23);
            g.DrawString("01:25", trayFont, goldClock, W - 78, tbY + 11);
            g.DrawString("20.12.2026", new Font("Segoe UI", 8.5f), new SolidBrush(Color.FromArgb(230, 245, 214, 132)), W - 96, tbY + 30);
        }

        return bmp;
    }

    private static void DrawTinyStar(Graphics g, float x, float y, float r, Brush brush)
    {
        float ir = r * 0.28f;
        PointF[] pts =
        {
            new(x, y - r), new(x + ir, y - ir),
            new(x + r, y), new(x + ir, y + ir),
            new(x, y + r), new(x - ir, y + ir),
            new(x - r, y), new(x - ir, y - ir)
        };
        g.FillPolygon(brush, pts);
    }

    private static GraphicsPath RoundedRect(float x, float y, float w, float h, float r)
    {
        float d = r * 2f;
        var p = new GraphicsPath();
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
