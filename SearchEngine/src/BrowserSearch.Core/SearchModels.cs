namespace BrowserSearch.Core;

/// <summary>Index size and average field lengths used by BM25F.</summary>
public sealed record IndexStatistics(
    long DocumentCount,
    double AverageTitleLength,
    double AverageUrlLength,
    double AverageDescriptionLength,
    double AverageBodyLength);

/// <summary>Document row used to build search results. Body is a short preview.</summary>
public sealed record SearchDocument(
    long Id,
    string Url,
    string Title,
    string Description,
    string Host,
    string Language,
    DateTimeOffset IndexedAt,
    string BodyPreview);

/// <summary>One dictionary entry, used by the typo corrector.</summary>
public sealed record TermEntry(string Term, int DocCount);

public sealed record SearchHit(
    string Url,
    string Title,
    string Snippet,
    string Site,
    string Language,
    double Score,
    DateTimeOffset IndexedAt);

public sealed record SearchResponse(
    string Query,
    int Page,
    int PerPage,
    long Total,
    long TookMs,
    string? Corrected,
    bool Partial,
    IReadOnlyList<SearchHit> Results)
{
    public static SearchResponse Empty(string query, int page, int perPage, long tookMs = 0) =>
        new(query, page, perPage, 0, tookMs, null, false, Array.Empty<SearchHit>());
}
