using System.Text.Json;

namespace Browser;

internal sealed class BrowserSettings
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Browser", "settings.json");

    public string Theme { get; set; } = "Тёмная";
    public bool DohEnabled { get; set; }
    public string DohProvider { get; set; } = "Cloudflare";

    public static BrowserSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
                return JsonSerializer.Deserialize<BrowserSettings>(File.ReadAllText(SettingsPath)) ?? new BrowserSettings();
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
