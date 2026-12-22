using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text.Json;

namespace NaviaGunbrellaCursor;

public sealed class SpriteManifest
{
    public GunbrellaMeta Gunbrella { get; set; } = new();
    public string? HandsOverlayFile { get; set; }
    public List<ChibiFrameMeta> ChibiFrames { get; set; } = new();
    public float BaseGunbrellaDrawWidth { get; set; } = 82f;
    public float BaseChibiDrawHeight { get; set; } = 134f;
}

public sealed class GunbrellaMeta
{
    public string File { get; set; } = "gunbrella.png";
    // Normalized [0..1] coordinates in image space:
    public float TipX { get; set; } = 0.04f;
    public float TipY { get; set; } = 0.04f;
    public float HandleGripX { get; set; } = 0.80f;
    public float HandleGripY { get; set; } = 0.82f;
}

public sealed class ChibiFrameMeta
{
    public string File { get; set; } = "";
    // Normalized [0..1] coordinates where Navia's two raised fists clamp onto the handle:
    public float GripPivotX { get; set; } = 0.50f;
    public float GripPivotY { get; set; } = 0.08f;
}

public sealed class SpriteAssets : IDisposable
{
    public Bitmap Gunbrella { get; }
    public GunbrellaMeta GunbrellaMeta { get; }
    public Bitmap? HandsOverlay { get; }
    public List<(Bitmap Image, ChibiFrameMeta Meta)> ChibiFrames { get; } = new();
    public float BaseGunbrellaDrawWidth { get; }
    public float BaseChibiDrawHeight { get; }

    private SpriteAssets(
        Bitmap gunbrella,
        GunbrellaMeta gunbrellaMeta,
        Bitmap? handsOverlay,
        List<(Bitmap, ChibiFrameMeta)> frames,
        float baseGunWidth,
        float baseChibiHeight)
    {
        Gunbrella = gunbrella;
        GunbrellaMeta = gunbrellaMeta;
        HandsOverlay = handsOverlay;
        ChibiFrames = frames;
        BaseGunbrellaDrawWidth = baseGunWidth;
        BaseChibiDrawHeight = baseChibiHeight;
    }

    public static SpriteAssets Load(string spritesDirectory)
    {
        string manifestPath = Path.Combine(spritesDirectory, "manifest.json");
        SpriteManifest manifest;
        if (File.Exists(manifestPath))
        {
            var json = File.ReadAllText(manifestPath);
            manifest = JsonSerializer.Deserialize<SpriteManifest>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new SpriteManifest();
        }
        else
        {
            throw new FileNotFoundException($"Missing sprite manifest at {manifestPath}");
        }

        string gunPath = Path.Combine(spritesDirectory, manifest.Gunbrella.File);
        var gun = LoadPremultiplied(gunPath);

        Bitmap? handsOverlay = null;
        if (!string.IsNullOrWhiteSpace(manifest.HandsOverlayFile))
        {
            string handsPath = Path.Combine(spritesDirectory, manifest.HandsOverlayFile);
            if (File.Exists(handsPath))
            {
                handsOverlay = LoadPremultiplied(handsPath);
            }
        }

        var frames = new List<(Bitmap, ChibiFrameMeta)>();
        foreach (var fm in manifest.ChibiFrames)
        {
            string framePath = Path.Combine(spritesDirectory, fm.File);
            frames.Add((LoadPremultiplied(framePath), fm));
        }

        if (frames.Count == 0)
        {
            throw new InvalidOperationException("Sprite manifest contains no chibi animation frames.");
        }

        return new SpriteAssets(
            gun,
            manifest.Gunbrella,
            handsOverlay,
            frames,
            manifest.BaseGunbrellaDrawWidth,
            manifest.BaseChibiDrawHeight);
    }

    private static Bitmap LoadPremultiplied(string path)
    {
        using var src = new Bitmap(path);
        var dst = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(dst);
        g.Clear(Color.Transparent);
        g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height));
        return dst;
    }

    public void Dispose()
    {
        Gunbrella.Dispose();
        HandsOverlay?.Dispose();
        foreach (var f in ChibiFrames)
        {
            f.Image.Dispose();
        }
        ChibiFrames.Clear();
    }
}
