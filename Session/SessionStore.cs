using System.Text.Json;

namespace Browser.Session;

public sealed class SessionTabState
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Url { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public bool Downloads { get; set; }
}

public sealed class SessionState
{
    public List<SessionTabState> Tabs { get; set; } = new();
    public int ActiveIndex { get; set; }
}

/// <summary>
/// Tab session on disk. Every save writes a temporary file and then replaces the real one,
/// so a crash during a write cannot destroy the previous session.
/// </summary>
public static class SessionStore
{
    private const int MaxTabs = 40;
    public static string FilePath { get; } = Path.Combine(BrowserSettings.Folder, "session.json");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static SessionState? Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            var state = JsonSerializer.Deserialize<SessionState>(File.ReadAllText(FilePath), Options);
            if (state?.Tabs is null || state.Tabs.Count == 0) return null;
            state.Tabs = state.Tabs.Take(MaxTabs).ToList();
            if (state.ActiveIndex < 0 || state.ActiveIndex >= state.Tabs.Count) state.ActiveIndex = 0;
            return state;
        }
        catch
        {
            return null;
        }
    }

    public static void Save(SessionState state)
    {
        try
        {
            Directory.CreateDirectory(BrowserSettings.Folder);
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(state, Options));
            File.Move(temp, FilePath, true);
        }
        catch
        {
            // A failed session write must not close or crash the browser.
        }
    }
}
