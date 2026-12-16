using System.Text.Json;

namespace Browser.History;

internal sealed record SearchQueryEntry(string Query, DateTime SearchedAtUtc);

internal static class SearchQueryStore
{
    private static readonly string PathName = Path.Combine(BrowserSettings.Folder, "search-queries.json");
    private static readonly object Gate = new();
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static IReadOnlyList<SearchQueryEntry> Snapshot()
    {
        // Migrate old search entries that were previously mixed into browsing history.
        var legacy = new HistoryStore().Snapshot()
            .Where(item => item.Title.StartsWith("Поиск: ", StringComparison.OrdinalIgnoreCase))
            .Select(item => new SearchQueryEntry(item.Title["Поиск: ".Length..], item.VisitedAtUtc))
            .ToList();

        lock (Gate)
        {
            var entries = LoadUnsafe();
            var changed = false;
            foreach (var item in legacy)
            {
                if (entries.Any(existing =>
                    existing.Query.Equals(item.Query, StringComparison.OrdinalIgnoreCase) &&
                    Math.Abs((existing.SearchedAtUtc - item.SearchedAtUtc).TotalSeconds) < 3))
                    continue;
                entries.Add(item);
                changed = true;
            }
            if (changed) SaveUnsafe(entries.TakeLast(10000).ToList());
            return entries.OrderByDescending(item => item.SearchedAtUtc).ToList();
        }
    }

    public static void Add(string query)
    {
        var value = (query ?? string.Empty).Trim();
        if (value.Length == 0) return;
        lock (Gate)
        {
            var entries = LoadUnsafe();
            entries.Add(new SearchQueryEntry(value, DateTime.UtcNow));
            SaveUnsafe(entries.TakeLast(10000).ToList());
        }
    }

    public static void Clear()
    {
        lock (Gate) SaveUnsafe(new List<SearchQueryEntry>());
    }

    public static void ClearLastDays(int days)
    {
        var cutoff = DateTime.UtcNow.AddDays(-Math.Clamp(days, 1, 36500));
        lock (Gate)
        {
            var entries = LoadUnsafe();
            entries.RemoveAll(item => item.SearchedAtUtc >= cutoff);
            SaveUnsafe(entries);
        }
    }

    private static List<SearchQueryEntry> LoadUnsafe()
    {
        try
        {
            if (!File.Exists(PathName)) return new();
            return JsonSerializer.Deserialize<List<SearchQueryEntry>>(File.ReadAllText(PathName), Options) ?? new();
        }
        catch { return new(); }
    }

    private static void SaveUnsafe(List<SearchQueryEntry> entries)
    {
        Directory.CreateDirectory(BrowserSettings.Folder);
        var temp = PathName + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(entries, Options));
        File.Move(temp, PathName, true);
    }
}
