namespace Browser.Downloads;

public sealed class DownloadEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Url { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public long TotalBytes { get; set; } = -1;
    public long ReceivedBytes { get; set; }
    public string State { get; set; } = "inprogress";
    public string? Error { get; set; }
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.Now;
}

public sealed record DownloadView(
    string Id,
    string FileName,
    string Url,
    string FilePath,
    long TotalBytes,
    long ReceivedBytes,
    string State,
    string? Error,
    long StartedAt);
