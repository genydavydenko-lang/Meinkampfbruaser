using System.Text.Json;

namespace Browser.History;

internal sealed class HistoryEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Url { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public DateTime VisitedAtUtc { get; set; } = DateTime.UtcNow;
}

internal sealed class HistoryStore
{
    private static readonly string PathName = Path.Combine(BrowserSettings.Folder, "history.json");
    private static readonly object Gate = new();
    private const int MaxEntries = 10000;
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public IReadOnlyList<HistoryEntry> Snapshot(string? query = null)
    {
        lock (Gate)
        {
            var entries = LoadUnsafe();
            if (!string.IsNullOrWhiteSpace(query))
            {
                var value = query.Trim();
                entries = entries.Where(item =>
                    item.Title.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                    item.Url.Contains(value, StringComparison.OrdinalIgnoreCase)).ToList();
            }
            return entries.OrderByDescending(item => item.VisitedAtUtc).ToList();
        }
    }

    public void Add(string url, string title)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return;

        lock (Gate)
        {
            var entries = LoadUnsafe();
            var existing = entries.FirstOrDefault(item =>
                item.Url.Equals(uri.AbsoluteUri, StringComparison.OrdinalIgnoreCase) &&
                DateTime.UtcNow - item.VisitedAtUtc < TimeSpan.FromSeconds(8));
            if (existing is not null)
            {
                if (!existing.Title.StartsWith("Поиск: ", StringComparison.OrdinalIgnoreCase) || title.StartsWith("Поиск: ", StringComparison.OrdinalIgnoreCase))
                    existing.Title = string.IsNullOrWhiteSpace(title) ? uri.Host : title.Trim();
                existing.VisitedAtUtc = DateTime.UtcNow;
            }
            else
            {
                entries.Add(new HistoryEntry
                {
                    Url = uri.AbsoluteUri,
                    Title = string.IsNullOrWhiteSpace(title) ? uri.Host : title.Trim(),
                    VisitedAtUtc = DateTime.UtcNow
                });
            }
            SaveUnsafe(entries.OrderByDescending(item => item.VisitedAtUtc).Take(MaxEntries).ToList());
        }
    }

    public void Clear()
    {
        lock (Gate) SaveUnsafe(new List<HistoryEntry>());
    }

    public void ClearLastDays(int days)
    {
        var cutoff = DateTime.UtcNow.AddDays(-Math.Clamp(days, 1, 36500));
        lock (Gate)
        {
            var entries = LoadUnsafe();
            entries.RemoveAll(item => item.VisitedAtUtc >= cutoff);
            SaveUnsafe(entries);
        }
    }

    public void ClearSearchEntries(int? lastDays = null)
    {
        lock (Gate)
        {
            var entries = LoadUnsafe();
            var cutoff = lastDays.HasValue ? DateTime.UtcNow.AddDays(-Math.Max(1, lastDays.Value)) : DateTime.MinValue;
            entries.RemoveAll(item => item.Title.StartsWith("Поиск: ", StringComparison.OrdinalIgnoreCase) && item.VisitedAtUtc >= cutoff);
            SaveUnsafe(entries);
        }
    }

    private static List<HistoryEntry> LoadUnsafe()
    {
        try
        {
            if (!File.Exists(PathName)) return new List<HistoryEntry>();
            return JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(PathName), Options)?
                .Where(item => !string.IsNullOrWhiteSpace(item.Url) && item.Url.Length <= 8192)
                .Take(MaxEntries).ToList() ?? new List<HistoryEntry>();
        }
        catch { return new List<HistoryEntry>(); }
    }

    private static void SaveUnsafe(List<HistoryEntry> entries)
    {
        try
        {
            Directory.CreateDirectory(BrowserSettings.Folder);
            var temp = PathName + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(entries, Options));
            File.Move(temp, PathName, true);
        }
        catch { }
    }
}