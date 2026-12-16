using System.Text.Json;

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
        state.Tabs = state.Tabs
            .Where(IsValid)
            .GroupBy(item => item.Id, StringComparer.Ordinal)
            .Select(group => group.First())
            .Take(200)
            .ToList();
        return state;
    }

    public void Save(WorkspaceState state)
    {
        state.Tabs = state.Tabs.Where(IsValid).Take(200).ToList();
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

    private static bool IsValid(WorkspaceTabLayout item) =>
        !string.IsNullOrWhiteSpace(item.Id) && item.Id.Length <= 80 &&
        double.IsFinite(item.X) && double.IsFinite(item.Y) &&
        double.IsFinite(item.Width) && double.IsFinite(item.Height) &&
        item.Width is >= 150 and <= 420 && item.Height is >= 110 and <= 320 &&
        (item.Group?.Length ?? 0) <= 60;
}

internal sealed class WorkspaceState
{
    public int Version { get; set; } = 3;
    public List<WorkspaceTabLayout> Tabs { get; set; } = new();
}

internal class WorkspaceTabLayout
{
    public string Id { get; set; } = string.Empty;
    public double X { get; set; } = 34;
    public double Y { get; set; } = 34;
    public double Width { get; set; } = 194;
    public double Height { get; set; } = 142;
    public string Group { get; set; } = "Вкладки";
}

internal sealed class WorkspaceTabView : WorkspaceTabLayout
{
    public string Title { get; set; } = "Новая вкладка";
    public string Url { get; set; } = string.Empty;
    public bool Active { get; set; }
    public string? Preview { get; set; }
    public string? Icon { get; set; }
}
