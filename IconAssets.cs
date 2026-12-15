using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Browser;

internal static class IconAssets
{
    private static readonly Dictionary<string, Image> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Sync = new();

    public static Image? Get(string name, string? theme, int size = 20)
    {
        var variant = GlassTheme.IsDark(theme) ? "Dark" : "Light";
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Icons", variant, name + ".png");
        return Load(path, size);
    }

    public static Image? GetLogo() =>
        Load(Path.Combine(AppContext.BaseDirectory, "Assets", "Brand", "app-logo.png"), null);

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
