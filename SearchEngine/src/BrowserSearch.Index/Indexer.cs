using System.Security.Cryptography;
using System.Text;
using BrowserSearch.Core;
using BrowserSearch.Storage;

namespace BrowserSearch.Index;

public sealed record IndexResult(IndexOutcome Outcome, long DocumentId, ExtractedPage Page);

/// <summary>Extracts text, normalizes, deduplicates and writes a page into storage.</summary>
public sealed class Indexer
{
    private readonly SqliteStore _store;
    private readonly TextExtractor _extractor;
    private readonly TimeProvider _clock;
    private readonly TimeSpan _nextCheck;

    public Indexer(SqliteStore store, TextExtractor? extractor = null, TimeProvider? clock = null, TimeSpan? nextCheck = null)
    {
        _store = store;
        _extractor = extractor ?? new TextExtractor();
        _clock = clock ?? TimeProvider.System;
        _nextCheck = nextCheck ?? TimeSpan.FromDays(7);
    }

    public static bool IsHtml(string? contentType) =>
        contentType is not null &&
        (contentType.Contains("text/html", StringComparison.OrdinalIgnoreCase) ||
         contentType.Contains("application/xhtml", StringComparison.OrdinalIgnoreCase));

    public async Task<IndexResult> IndexAsync(FetchedPage page, CancellationToken cancellationToken = default)
    {
        if (!IsHtml(page.ContentType))
        {
            var empty = new ExtractedPage(page.FinalUrl, string.Empty, string.Empty, string.Empty, Array.Empty<string>(), false, null);
            return new IndexResult(IndexOutcome.Skipped, 0, empty);
        }

        var extracted = _extractor.Extract(page.Body, new Uri(page.FinalUrl));
        if (extracted.NoIndex)
            return new IndexResult(IndexOutcome.Skipped, 0, extracted);

        var title = TextNormalizer.Normalize(extracted.Title);
        var description = TextNormalizer.Normalize(extracted.Description);
        var body = TextNormalizer.Normalize(extracted.Text);
        var urlText = TextNormalizer.UrlText(extracted.Url);

        if (body.Length == 0 && title.Length == 0)
            return new IndexResult(IndexOutcome.Skipped, 0, extracted);

        var terms = BuildTerms(title, urlText, description, body);
        if (terms.Count == 0)
            return new IndexResult(IndexOutcome.Skipped, 0, extracted);

        var bodyTokens = Tokenizer.Tokenize(body);
        var simHash = SimHash.Compute(bodyTokens);
        var contentHash = SHA256.HashData(Encoding.UTF8.GetBytes(title + "\n" + description + "\n" + body));
        var hashText = Convert.ToHexString(contentHash);

        var document = new StoredDocument(
            extracted.Url,
            UrlTools.HostOf(extracted.Url),
            TextNormalizer.Collapse(extracted.Title),
            TextNormalizer.Collapse(extracted.Description),
            LanguageDetector.Detect(body + " " + title),
            body,
            page.StatusCode,
            _clock.GetUtcNow());

        var lengths = new
        {
            Title = Tokenizer.Tokenize(title).Count,
            Url = Tokenizer.Tokenize(urlText).Count,
            Description = Tokenizer.Tokenize(description).Count,
            Body = bodyTokens.Count
        };

        var saved = await _store.SaveDocumentAsync(
            document,
            hashText,
            simHash,
            terms,
            lengths.Title,
            lengths.Url,
            lengths.Description,
            lengths.Body,
            _nextCheck,
            cancellationToken);

        var outcome = saved.Duplicate
            ? IndexOutcome.Duplicate
            : saved.Inserted ? IndexOutcome.Indexed : IndexOutcome.Unchanged;

        return new IndexResult(outcome, saved.DocumentId, extracted);
    }

    public static Dictionary<string, FieldTerm> BuildTerms(string title, string urlText, string description, string body)
    {
        var map = new Dictionary<string, FieldTerm>(StringComparer.Ordinal);

        Add(title, 0);
        Add(urlText, 1);
        Add(description, 2);
        Add(body, 3);

        return map;

        void Add(string text, int field)
        {
            foreach (var token in Tokenizer.Tokenize(text))
            {
                map.TryGetValue(token, out var counts);
                map[token] = field switch
                {
                    0 => counts with { Title = counts.Title + 1 },
                    1 => counts with { Url = counts.Url + 1 },
                    2 => counts with { Description = counts.Description + 1 },
                    _ => counts with { Body = counts.Body + 1 }
                };
            }
        }
    }
}
