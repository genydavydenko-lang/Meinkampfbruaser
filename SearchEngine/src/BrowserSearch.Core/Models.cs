namespace BrowserSearch.Core;

/// <summary>Limits for one crawl run. All values are owner-approved defaults.</summary>
public sealed record CrawlPolicy
{
    public int MaxDepth { get; init; } = 2;
    public int MaxPagesPerSite { get; init; } = 200;
    public int MaxTotalDocuments { get; init; } = 2000;
    public int ConcurrentFetches { get; init; } = 2;
    public TimeSpan MinDelayPerHost { get; init; } = TimeSpan.FromSeconds(1);
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(15);
    public int MaxRedirects { get; init; } = 5;
    public long MaxBodyBytes { get; init; } = 8 * 1024 * 1024;
    public string UserAgent { get; init; } = "BrowserSearchBot/0.1";
    public bool RespectRobots { get; init; } = true;
    public int MaxSitemapUrlsPerSite { get; init; } = 200;
}

public sealed record CrawlJob(long Id, string Url, string Host, int Depth, int Attempts = 0);

public sealed record FetchedPage(
    string RequestedUrl,
    string FinalUrl,
    int StatusCode,
    string? ContentType,
    string Body,
    string? ETag = null);

public sealed record ExtractedPage(
    string Url,
    string Title,
    string Description,
    string Text,
    IReadOnlyList<string> Links,
    bool NoIndex,
    string? Canonical);

public sealed record StoredDocument(
    string Url,
    string Host,
    string Title,
    string Description,
    string Language,
    string Body,
    int HttpStatus,
    DateTimeOffset FetchedAt);

/// <summary>Term frequency per field, used by BM25F ranking later.</summary>
public readonly record struct FieldTerm(int Title, int Url, int Description, int Body)
{
    public int Total => Title + Url + Description + Body;
}

public sealed record SiteRecord(
    string Host,
    bool Enabled,
    int MaxDepth,
    int MaxPages,
    int CrawlDelayMs);

public sealed record SaveDocumentResult(long DocumentId, bool Inserted, bool Duplicate);

public enum IndexOutcome
{
    Indexed,
    Unchanged,
    Duplicate,
    Skipped
}

public sealed record CrawlRunResult(int Fetched, int Indexed, int Skipped, int Failed, bool LimitReached);

public interface IPageFetcher
{
    Task<FetchedPage?> FetchAsync(string url, CancellationToken cancellationToken);
}
