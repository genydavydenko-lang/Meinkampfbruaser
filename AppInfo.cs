using System.Reflection;

namespace Browser;

/// <summary>
/// Reads the build stamp that the MSBuild target writes next to the executable,
/// so the running browser shows the same version that is written on the download.
/// </summary>
internal static class AppInfo
{
    private static readonly Lazy<IReadOnlyDictionary<string, string>> Fields = new(Read);

    public static string Version =>
        Fields.Value.TryGetValue("Version", out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";

    public static string BuildDate => Fields.Value.TryGetValue("Built", out var value) ? value : "неизвестно";
    public static string Commit => Fields.Value.TryGetValue("Commit", out var value) ? value : "unknown";
    public static string BuildType => Fields.Value.TryGetValue("Type", out var value) ? value : "local";

    public static string Short => $"PacketStauzer {Version} · {Commit}";

    private static IReadOnlyDictionary<string, string> Read()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "VERSION.txt");
            if (!File.Exists(path)) return result;
            foreach (var line in File.ReadAllLines(path))
            {
                // MSBuild writes one semicolon-separated stamp line. Parse every key/value pair.
                foreach (var field in line.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var split = field.IndexOf(':');
                    if (split <= 0) continue;
                    var key = field[..split].Trim();
                    var value = field[(split + 1)..].Trim();
                    if (key.Length > 0) result[key] = value;
                }
            }
        }
        catch
        {
            // A missing stamp must never stop the browser.
        }
        return result;
    }
}
