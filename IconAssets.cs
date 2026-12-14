using System.Drawing;

namespace Browser;

internal static class IconAssets
{
    private static readonly Dictionary<string, Image> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Sync = new();

    public static Image? Get(string name, string? theme)
    {
        var variant = GlassTheme.IsDark(theme) ? "Dark" : "Light";
        return Load(Path.Combine(AppContext.BaseDirectory, "Assets", "Icons", variant, name + ".png"));
    }

    public static Image? GetLogo() =>
        Load(Path.Combine(AppContext.BaseDirectory, "Assets", "Brand", "app-logo.png"));

    private static Image? Load(string path)
    {
        if (!File.Exists(path)) return null;

        lock (Sync)
        {
            if (Cache.TryGetValue(path, out var cached)) return cached;

            try
            {
                using var source = Image.FromFile(path);
                var image = new Bitmap(source);
                Cache[path] = image;
                return image;
            }
            catch
            {
                return null;
            }
        }
    }
}
