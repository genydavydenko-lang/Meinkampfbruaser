using System.Text.Json;
using System.Text.Json.Serialization;

namespace Browser.Workspace;

internal sealed class WorkspaceStore
{
    private static readonly string FilePath = Path.Combine(BrowserSettings.Folder, "workspace.json");
    private static readonly string BackupPath = FilePath + ".bak";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public WorkspaceState Load()
    {
        Directory.CreateDirectory(BrowserSettings.Folder);
        var state = TryRead(FilePath) ?? TryRead(BackupPath) ?? new WorkspaceState();
        state.Cards = state.Cards
            .Where(IsValid)
            .GroupBy(x => x.Id, StringComparer.Ordinal)
            .Select(g => g.First())
            .Take(200)
            .ToList();
        return state;
    }

    public void Save(WorkspaceState state)
    {
        state.Cards = state.Cards.Where(IsValid).Take(200).ToList();
        Directory.CreateDirectory(BrowserSettings.Folder);
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(state, JsonOptions));
        if (File.Exists(FilePath))
        {
            try { File.Replace(temp, FilePath, BackupPath, true); }
            catch
            {
                File.Copy(FilePath, BackupPath, true);
                File.Move(temp, FilePath, true);
            }
        }
        else File.Move(temp, FilePath);
    }

    private static WorkspaceState? TryRead(string path)
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<WorkspaceState>(File.ReadAllText(path)) : null; }
        catch { return null; }
    }

    private static bool IsValid(WorkspaceCard card)
    {
        if (string.IsNullOrWhiteSpace(card.Id) || card.Id.Length > 80 ||
            string.IsNullOrWhiteSpace(card.Title) || card.Title.Length > 100 ||
            string.IsNullOrWhiteSpace(card.Url) || card.Url.Length > 2048) return false;
        return Uri.TryCreate(card.Url, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }
}

internal sealed class WorkspaceState
{
    public int Version { get; set; } = 1;
    public List<WorkspaceCard> Cards { get; set; } = new()
    {
        new() { Id = "yandex", Title = "Яндекс", Url = "https://yandex.ru", X = 36, Y = 36 },
        new() { Id = "youtube", Title = "YouTube", Url = "https://youtube.com", X = 236, Y = 36 },
        new() { Id = "github", Title = "GitHub", Url = "https://github.com", X = 436, Y = 36 }
    };
}

internal sealed class WorkspaceCard
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "Новая ссылка";
    public string Url { get; set; } = "https://example.com";
    public string Group { get; set; } = "Без группы";
    public double X { get; set; } = 36;
    public double Y { get; set; } = 36;
    public double Width { get; set; } = 176;
    public double Height { get; set; } = 132;
    public bool Pinned { get; set; }
}
