using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO.Compression;

namespace Browser;

internal static class IconAssets
{
    private static readonly Dictionary<string, Image> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Sync = new();
    private static readonly Lazy<Dictionary<string, byte[]>> IdentityFiles = new(LoadIdentityFiles);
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

    private static Dictionary<string, byte[]> LoadIdentityFiles()
    {
        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var archivePath = Path.Combine(AppContext.BaseDirectory, "Assets", "Identity", "packetstauzer_identity.zip");
        if (!File.Exists(archivePath)) return files;
        try
        {
            using var archive = ZipFile.OpenRead(archivePath);
            foreach (var entry in archive.Entries)
            {
                if (!entry.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                using var input = entry.Open();
                using var output = new MemoryStream();
                input.CopyTo(output);
                files[Path.GetFileName(entry.FullName)] = output.ToArray();
            }
        }
        catch { /* Missing or damaged artwork falls back to the built-in icon set. */ }
        return files;
    }

    private static Image? LoadIdentity(string name, string variant, int size)
    {
        if (!new[] { "downloads", "extensions", "passwords", "updates", "logo" }.Contains(name)) return null;
        var files = IdentityFiles.Value;
        if (files.Count == 0) return null;
        var chosenSize = IdentitySizes
            .Where(candidate => files.ContainsKey($"{name}-{variant}-{candidate}.png"))
            .OrderBy(candidate => Math.Abs(candidate - size))
            .FirstOrDefault();
        if (chosenSize == 0) return null;

        var entryName = $"{name}-{variant}-{chosenSize}.png";
        var cacheKey = "identity|" + entryName + "|" + size;
        lock (Sync)
        {
            if (Cache.TryGetValue(cacheKey, out var cached)) return cached;
            try
            {
                using var stream = new MemoryStream(files[entryName], writable: false);
                using var source = Image.FromStream(stream);
                var bitmap = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    graphics.Clear(Color.Transparent);
                    graphics.CompositingMode = CompositingMode.SourceOver;
                    graphics.CompositingQuality = CompositingQuality.HighQuality;
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.SmoothingMode = SmoothingMode.HighQuality;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.DrawImage(source, new Rectangle(0, 0, size, size));
                }
                Cache[cacheKey] = bitmap;
                return bitmap;
            }
            catch { return null; }
        }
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
