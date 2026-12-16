using System.Text.Json;

namespace Browser;

internal sealed class BrowserSettings
{
    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Browser");

    private static readonly string SettingsPath = Path.Combine(Folder, "settings.json");

    public string Theme { get; set; } = "Тёмная";
    public string SearchEngine { get; set; } = "Yandex";
    public bool DohEnabled { get; set; }
    public string DohProvider { get; set; } = "Cloudflare";
    public string CustomDohUrl { get; set; } = "https://dns.google/dns-query{?dns}";
    public string DefaultProtocol { get; set; } = "https";
    public int SidebarWidth { get; set; } = 220;
    public string GitHubTokenProtected { get; set; } = string.Empty;

    public static BrowserSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var settings = JsonSerializer.Deserialize<BrowserSettings>(File.ReadAllText(SettingsPath)) ?? new BrowserSettings();
                if (settings.DefaultProtocol is not ("http" or "https")) settings.DefaultProtocol = "https";
                if (settings.SearchEngine is not ("Yandex" or "LocalIndex")) settings.SearchEngine = "Yandex";
                // Migrate the old wide default once; preserve widths the user deliberately saved.
                if (settings.SidebarWidth == 340) settings.SidebarWidth = 220;
                settings.SidebarWidth = Math.Clamp(settings.SidebarWidth, 190, 340);
                return settings;
            }
        }
        catch { }
        return new BrowserSettings();
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
