using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Browser;

internal static class IconAssets
{
    private static readonly Dictionary<string, Image> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Sync = new();
    private static readonly int[] IdentitySizes = { 16, 20, 24, 32, 48, 64, 128, 256 };

    public static Image? Get(string name, string? theme, int size = 20)
    {
        var variant = GlassTheme.IsDark(theme) ? "dark" : "light";
        var identityName = name switch
        {
            "action-downloads" => "downloads",
            "action-update" => "updates",
            _ => name.ToLowerInvariant()
        };
        var identity = LoadIdentity(identityName, variant, size);
        if (identity is not null) return identity;

        var legacyVariant = variant == "dark" ? "Dark" : "Light";
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Icons", legacyVariant, name + ".png");
        return Load(path, size);
    }

    public static Image? GetLogo(string? theme = null, int size = 32) =>
        LoadIdentity("logo", GlassTheme.IsDark(theme) ? "dark" : "light", size) ??
        Load(Path.Combine(AppContext.BaseDirectory, "Assets", "Brand", "app-logo.png"), null);

    private static Image? LoadIdentity(string name, string variant, int size)
    {
        if (!new[] { "downloads", "extensions", "passwords", "updates", "logo" }.Contains(name)) return null;
        var folder = Path.Combine(AppContext.BaseDirectory, "Assets", "Identity");
        var chosenSize = IdentitySizes
            .Where(candidate => File.Exists(Path.Combine(folder, $"{name}-{variant}-{candidate}.png")))
            .OrderBy(candidate => Math.Abs(candidate - size))
            .FirstOrDefault();
        if (chosenSize == 0) return null;
        var path = Path.Combine(folder, $"{name}-{variant}-{chosenSize}.png");
        return Load(path, size);
    }

    private static Image? Load(string path, int? size)
    {
        if (!File.Exists(path)) return null;
        var cacheKey = path + (size.HasValue ? $"|{size.Value}" : "|original");

        lock (Sync)
        {
            if (Cache.TryGetValue(cacheKey, out var cached)) return cached;

            try
            {
                using var source = Image.FromFile(path);
                Bitmap image;
                if (size is int iconSize)
                {
                    image = new Bitmap(iconSize, iconSize, PixelFormat.Format32bppPArgb);
                    using var graphics = Graphics.FromImage(image);
                    graphics.Clear(Color.Transparent);
                    graphics.CompositingMode = CompositingMode.SourceOver;
                    graphics.CompositingQuality = CompositingQuality.HighQuality;
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.SmoothingMode = SmoothingMode.HighQuality;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.DrawImage(source, new Rectangle(0, 0, iconSize, iconSize));
                }
                else
                {
                    image = new Bitmap(source);
                }

                Cache[cacheKey] = image;
                return image;
            }
            catch
            {
                return null;
            }
        }
    }
}
