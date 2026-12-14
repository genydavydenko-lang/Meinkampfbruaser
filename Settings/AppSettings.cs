using System.Text.Json;
using System.Text.Json.Serialization;

namespace Browser.Settings;

public enum ThemeKind
{
    Dark,
    Light,
}

public enum DohMode
{
    System,
    Cloudflare,
    Google,
    Quad9,
    Custom,
}

/// <summary>User settings. Stored as JSON in %LOCALAPPDATA%\Browser\settings.json.</summary>
public sealed class AppSettings
{
    public ThemeKind Theme { get; set; } = ThemeKind.Dark;
    public bool DohEnabled { get; set; }
    public DohMode DohProvider { get; set; } = DohMode.System;
    public string CustomDohTemplate { get; set; } = string.Empty;

    [JsonIgnore]
    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Browser");

    [JsonIgnore]
    public static string FilePath => Path.Combine(Folder, "settings.json");

    [JsonIgnore]
    public string? DohTemplate => !DohEnabled ? null : DohProvider switch
    {
        DohMode.Cloudflare => "https://cloudflare-dns.com/dns-query{?dns}",
        DohMode.Google => "https://dns.google/dns-query{?dns}",
        DohMode.Quad9 => "https://dns.quad9.net/dns-query{?dns}",
        DohMode.Custom => CustomDohTemplate.Trim(),
        _ => null,
    };

    [JsonIgnore]
    public string DohStatusText
    {
        get
        {
            if (!DohEnabled) return "Системный DNS Windows";
            return DohProvider switch
            {
                DohMode.Cloudflare => "Cloudflare (https://cloudflare-dns.com/dns-query)",
                DohMode.Google => "Google Public DNS (https://dns.google/dns-query)",
                DohMode.Quad9 => "Quad9 (https://dns.quad9.net/dns-query)",
                DohMode.Custom => string.IsNullOrWhiteSpace(CustomDohTemplate) ? "Свой сервер не задан" : CustomDohTemplate.Trim(),
                _ => "Системный DNS Windows",
            };
        }
    }

    public AppSettings Copy() => new()
    {
        Theme = Theme,
        DohEnabled = DohEnabled,
        DohProvider = DohProvider,
        CustomDohTemplate = CustomDohTemplate,
    };

    public bool DnsEquals(AppSettings other) =>
        DohEnabled == other.DohEnabled &&
        DohProvider == other.DohProvider &&
        string.Equals(CustomDohTemplate.Trim(), other.CustomDohTemplate.Trim(), StringComparison.Ordinal);

    /// <summary>An endpoint is usable only if it is an absolute https URL without spaces.</summary>
    public static bool IsValidTemplate(string? value)
    {
        var text = (value ?? string.Empty).Trim();
        if (text.Length == 0 || text.Any(char.IsWhiteSpace)) return false;
        var probe = text.Replace("{?dns}", string.Empty, StringComparison.Ordinal);
        return Uri.TryCreate(probe, UriKind.Absolute, out var uri) &&
               uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new AppSettings();
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options) ?? new AppSettings();
            if (!Enum.IsDefined(settings.Theme)) settings.Theme = ThemeKind.Dark;
            if (!Enum.IsDefined(settings.DohProvider)) settings.DohProvider = DohMode.System;
            if (settings.DohProvider == DohMode.Custom && !IsValidTemplate(settings.CustomDohTemplate))
                settings.DohEnabled = false;
            return settings;
        }
        catch
        {
            return new AppSettings();
        }
    }

    /// <summary>Writes a temporary file first, so a crash cannot leave a half-written settings file.</summary>
    public void Save()
    {
        Directory.CreateDirectory(Folder);
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, Options));
        File.Move(temp, FilePath, true);
    }
}
