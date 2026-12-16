using System.Diagnostics;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace Browser.Downloads;

/// <summary>
/// Owns all downloads: real WebView2 download operations, their history and retries.
/// The default WebView2 download dialog is suppressed; the internal downloads page is the only UI.
/// </summary>
public sealed class DownloadManager
{
    public const string StateInProgress = "inprogress";
    public const string StateCompleted = "completed";
    public const string StateInterrupted = "interrupted";
    public const string StateCancelled = "cancelled";

    public static DownloadManager Instance { get; } = new();

    private readonly object _gate = new();
    private readonly List<DownloadEntry> _entries = new();
    private readonly Dictionary<string, CoreWebView2DownloadOperation> _operations = new();
    private readonly Dictionary<CoreWebView2DownloadOperation, string> _operationIds = new();
    private readonly Dictionary<string, CancellationTokenSource> _retryTokens = new();
    private readonly HttpClient _http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private readonly string _storePath = Path.Combine(BrowserSettings.Folder, "downloads.json");
    private readonly JsonSerializerOptions _json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static string DownloadsFolder
    {
        get
        {
            var known = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            return Directory.Exists(known) ? known : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }
    }

    private DownloadManager()
    {
        Load();
    }

    public void Attach(CoreWebView2 core)
    {
        core.DownloadStarting += (_, e) => OnDownloadStarting(e);
    }

    private void OnDownloadStarting(CoreWebView2DownloadStartingEventArgs e)
    {
        var operation = e.DownloadOperation;
        var path = e.ResultFilePath;
        if (string.IsNullOrWhiteSpace(path))
        {
            var name = Uri.TryCreate(operation.Uri, UriKind.Absolute, out var uri)
                ? Path.GetFileName(uri.LocalPath)
                : "download";
            if (string.IsNullOrWhiteSpace(name)) name = "download";
            path = Path.Combine(DownloadsFolder, name);
        }

        // Our downloads page replaces the default WebView2 dialog. The download itself still runs in WebView2.
        e.ResultFilePath = path;
        e.Handled = true;

        var entry = new DownloadEntry
        {
            Url = operation.Uri,
            FileName = Path.GetFileName(path),
            FilePath = path,
            TotalBytes = ToLong(operation.TotalBytesToReceive),
            ReceivedBytes = ToLong(operation.BytesReceived),
        };
        lock (_gate)
        {
            _entries.Insert(0, entry);
            _operations[entry.Id] = operation;
            _operationIds[operation] = entry.Id;
        }

        operation.BytesReceivedChanged += (_, _) => UpdateProgress(operation);
        operation.StateChanged += (_, _) => UpdateState(operation);
        Save();
    }

    private void UpdateProgress(CoreWebView2DownloadOperation operation)
    {
        string? id;
        lock (_gate)
        {
            if (!_operationIds.TryGetValue(operation, out id)) return;
            if (Find(id) is not { } entry) return;
            entry.ReceivedBytes = ToLong(operation.BytesReceived);
            var total = ToLong(operation.TotalBytesToReceive);
            if (total > 0) entry.TotalBytes = total;
        }
    }

    private void UpdateState(CoreWebView2DownloadOperation operation)
    {
        string? id;
        lock (_gate)
        {
            if (!_operationIds.TryGetValue(operation, out id)) return;
            if (Find(id) is not { } entry) return;
            switch (operation.State)
            {
                case CoreWebView2DownloadState.Completed:
                    entry.State = StateCompleted;
                    entry.FinishedAt = DateTimeOffset.Now;
                    var total = ToLong(operation.TotalBytesToReceive);
                    if (total > 0) entry.TotalBytes = total;
                    entry.ReceivedBytes = entry.TotalBytes > 0 ? entry.TotalBytes : Math.Max(entry.ReceivedBytes, ToLong(operation.BytesReceived));
                    entry.Error = null;
                    RemoveOperation(operation, id);
                    break;
                case CoreWebView2DownloadState.Interrupted:
                    entry.State = StateInterrupted;
                    entry.FinishedAt = DateTimeOffset.Now;
                    entry.Error = operation.InterruptReason == CoreWebView2DownloadInterruptReason.None
                        ? "Загрузка прервана"
                        : operation.InterruptReason.ToString();
                    RemoveOperation(operation, id);
                    break;
            }
        }
        Save();
    }

    private void RemoveOperation(CoreWebView2DownloadOperation operation, string id)
    {
        _operations.Remove(id);
        _operationIds.Remove(operation);
    }

    private DownloadEntry? Find(string id) => _entries.FirstOrDefault(e => e.Id == id);

    private static long ToLong(ulong? value) =>
        value is { } bytes && bytes <= long.MaxValue ? (long)bytes : -1;

    private static long ToLong(long value) => value;

    public bool Cancel(string id)
    {
        lock (_gate)
        {
            if (_retryTokens.TryGetValue(id, out var retry))
            {
                retry.Cancel();
                return true;
            }
            if (_operations.TryGetValue(id, out var operation))
            {
                operation.Cancel();
                if (Find(id) is { } entry)
                {
                    entry.State = StateCancelled;
                    entry.FinishedAt = DateTimeOffset.Now;
                    entry.Error = null;
                }
                RemoveOperation(operation, id);
                Save();
                return true;
            }
            return false;
        }
    }

    public bool CanRetry(string id)
    {
        lock (_gate)
        {
            var entry = Find(id);
            return entry is not null && entry.State is StateInterrupted or StateCancelled &&
                   Uri.TryCreate(entry.Url, UriKind.Absolute, out var uri) &&
                   (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }
    }

    /// <summary>Retry uses a fresh HTTP request to the same path. It cannot reuse WebView2 cookies.</summary>
    public void Retry(string id)
    {
        DownloadEntry? entry;
        CancellationTokenSource cts;
        lock (_gate)
        {
            entry = Find(id);
            if (entry is null || !CanRetry(id)) return;
            if (_retryTokens.ContainsKey(id)) return;
            entry.State = StateInProgress;
            entry.FinishedAt = null;
            entry.ReceivedBytes = 0;
            entry.TotalBytes = -1;
            entry.Error = null;
            cts = new CancellationTokenSource();
            _retryTokens[id] = cts;
        }
        Save();
        _ = Task.Run(() => RetryAsync(entry, cts));
    }

    private async Task RetryAsync(DownloadEntry entry, CancellationTokenSource cts)
    {
        try
        {
            using var response = await _http.GetAsync(entry.Url, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? -1;
            lock (_gate)
            {
                entry.TotalBytes = total;
            }
            var directory = Path.GetDirectoryName(entry.FilePath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            await using (var input = await response.Content.ReadAsStreamAsync(cts.Token))
            await using (var output = new FileStream(entry.FilePath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await input.ReadAsync(buffer, cts.Token)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), cts.Token);
                    lock (_gate)
                    {
                        entry.ReceivedBytes += read;
                    }
                }
            }
            lock (_gate)
            {
                entry.State = StateCompleted;
                entry.FinishedAt = DateTimeOffset.Now;
                if (entry.TotalBytes < 0) entry.TotalBytes = entry.ReceivedBytes;
                entry.Error = null;
            }
        }
        catch (OperationCanceledException)
        {
            lock (_gate)
            {
                if (entry.State == StateInProgress) { entry.State = StateCancelled; entry.FinishedAt = DateTimeOffset.Now; }
            }
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                entry.State = StateInterrupted;
                entry.FinishedAt = DateTimeOffset.Now;
                entry.Error = ex.Message;
            }
        }
        finally
        {
            lock (_gate) _retryTokens.Remove(entry.Id);
            Save();
        }
    }

    public bool Remove(string id)
    {
        lock (_gate)
        {
            if (_operations.ContainsKey(id) || _retryTokens.ContainsKey(id)) return false;
            var entry = Find(id);
            if (entry is null) return false;
            _entries.Remove(entry);
        }
        Save();
        return true;
    }

    public string? OpenFile(string id)
    {
        var entry = SnapshotEntry(id);
        if (entry is null) return "Запись не найдена.";
        if (!File.Exists(entry.FilePath)) return "Файл не найден: " + entry.FilePath;
        try
        {
            Process.Start(new ProcessStartInfo(entry.FilePath) { UseShellExecute = true });
            return null;
        }
        catch (Exception ex)
        {
            return "Не удалось открыть файл: " + ex.Message;
        }
    }

    public string? OpenFolder(string id)
    {
        var entry = SnapshotEntry(id);
        if (entry is null) return "Запись не найдена.";
        try
        {
            var target = File.Exists(entry.FilePath)
                ? $"/select,\"{entry.FilePath}\""
                : $"\"{Path.GetDirectoryName(entry.FilePath) ?? DownloadsFolder}\"";
            Process.Start(new ProcessStartInfo("explorer.exe", target) { UseShellExecute = true });
            return null;
        }
        catch (Exception ex)
        {
            return "Не удалось открыть папку: " + ex.Message;
        }
    }

    public string? OpenDownloadsFolder()
    {
        try
        {
            Directory.CreateDirectory(DownloadsFolder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{DownloadsFolder}\"") { UseShellExecute = true });
            return null;
        }
        catch (Exception ex)
        {
            return "Не удалось открыть папку загрузок: " + ex.Message;
        }
    }

    public IReadOnlyList<DownloadView> Snapshot()
    {
        lock (_gate)
        {
            return _entries.Select(e => new DownloadView(e.Id, e.FileName, e.TotalBytes, e.ReceivedBytes, e.State, e.Error,
                e.StartedAt.ToUnixTimeMilliseconds(), e.FinishedAt?.ToUnixTimeMilliseconds())).ToList();
        }
    }

    private DownloadEntry? SnapshotEntry(string id)
    {
        lock (_gate) return Find(id) is { } entry ? new DownloadEntry
        {
            Id = entry.Id,
            FileName = entry.FileName,
            FilePath = entry.FilePath,
            Url = entry.Url,
            State = entry.State,
        } : null;
    }

    public void Save()
    {
        try
        {
            string json;
            lock (_gate) json = JsonSerializer.Serialize(_entries, _json);
            Directory.CreateDirectory(BrowserSettings.Folder);
            var temp = _storePath + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, _storePath, true);
        }
        catch
        {
            // History is best-effort; a failed write must not close the browser.
        }
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_storePath)) return;
            var items = JsonSerializer.Deserialize<List<DownloadEntry>>(File.ReadAllText(_storePath), _json);
            if (items is null) return;
            lock (_gate)
            {
                foreach (var item in items.Take(500))
                {
                    if (string.IsNullOrWhiteSpace(item.Id)) continue;
                    if (item.State == StateInProgress)
                    {
                        item.State = StateInterrupted;
                        item.FinishedAt ??= DateTimeOffset.Now;
                        item.Error = "Браузер был закрыт во время загрузки";
                    }
                    _entries.Add(item);
                }
            }
        }
        catch
        {
            // A broken history file starts an empty list.
        }
    }
}
