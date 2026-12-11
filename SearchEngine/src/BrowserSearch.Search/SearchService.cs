using System.Diagnostics;
using BrowserSearch.Core;
using BrowserSearch.Index;

namespace BrowserSearch.Search;

/// <summary>Query to ranked results: BM25F, AND with OR fallback, typo fix, pagination.</summary>
public sealed class SearchService
{
    private readonly Storage.SqliteStore _store;
    private readonly TypoCorrector _corrector;
    private readonly Bm25Settings _settings;
    private readonly TimeProvider _clock;

    public SearchService(
        Storage.SqliteStore store,
        Bm25Settings? settings = null,
        TimeProvider? clock = null,
        TypoCorrector? corrector = null)
    {
        _store = store;
        _settings = settings ?? new Bm25Settings();
        _clock = clock ?? TimeProvider.System;
        _corrector = corrector ?? new TypoCorrector(store);
    }

    public Bm25Settings Settings => _settings;

    public async Task<SearchResponse> SearchAsync(
        string? query,
        int page = 1,
        int perPage = 10,
        string? language = null,
        CancellationToken cancellationToken = default)
    {
        var started = Stopwatch.GetTimestamp();
        var rawQuery = (query ?? string.Empty).Trim();
        page = Math.Max(1, page);
        perPage = Math.Clamp(perPage, 1, _settings.MaxPerPage);

        var parsed = QueryParser.Tokenize(rawQuery);
        var tokens = SnippetBuilder.RemoveStopWords(parsed);
        if (tokens.Count == 0)
            return SearchResponse.Empty(rawQuery, page, perPage, Elapsed(started));

        var stats = await _store.GetIndexStatisticsAsync(cancellationToken);
        if (stats.DocumentCount == 0)
            return SearchResponse.Empty(rawQuery, page, perPage, Elapsed(started));

        var groups = new List<TermGroup>();
        var corrections = new List<string>();

        foreach (var token in tokens)
        {
            var postings = await _store.GetLivePostingsAsync(token, cancellationToken);
            if (postings.Count > 0)
            {
                groups.Add(new TermGroup(token, postings));
                continue;
            }

            var suggestions = await _corrector.SuggestAsync(token, cancellationToken);
            var merged = new Dictionary<long, FieldTerm>();
            var used = new List<string>();

            foreach (var suggestion in suggestions)
            {
                var suggestionPostings = await _store.GetLivePostingsAsync(suggestion, cancellationToken);
                if (suggestionPostings.Count == 0)
                    continue;

                used.Add(suggestion);
                foreach (var posting in suggestionPostings)
                {
                    if (merged.TryGetValue(posting.DocumentId, out var existing))
                    {
                        merged[posting.DocumentId] = new FieldTerm(
                            existing.Title + posting.TermFrequency.Title,
                            existing.Url + posting.TermFrequency.Url,
                            existing.Description + posting.TermFrequency.Description,
                            existing.Body + posting.TermFrequency.Body);
                    }
                    else
                    {
                        merged[posting.DocumentId] = posting.TermFrequency;
                    }
                }
            }

            if (merged.Count == 0)
            {
                groups.Add(new TermGroup(token, Array.Empty<(long, FieldTerm)>()));
                continue;
            }

            groups.Add(new TermGroup(used[0], merged));
            corrections.Add(token + " → " + used[0]);
        }

        var withPostings = groups.Where(group => group.DocumentFrequency > 0).ToList();
        if (withPostings.Count == 0)
            return SearchResponse.Empty(rawQuery, page, perPage, Elapsed(started));

        var partial = withPostings.Count != groups.Count;
        var candidates = Intersect(groups);
        if (candidates.Count == 0)
        {
            candidates = Union(withPostings);
            partial = true;
        }

        var lengths = await _store.GetDocumentLengthsAsync(candidates.ToList(), cancellationToken);
        var headers = await _store.GetSearchDocumentsAsync(candidates.ToList(), cancellationToken: cancellationToken);
        var byId = headers.ToDictionary(document => document.Id);

        var normalizedQuery = QueryParser.Normalize(rawQuery);
        var scored = new List<(long DocumentId, double Score, SearchDocument Document)>(candidates.Count);
        var now = _clock.GetUtcNow();

        foreach (var documentId in candidates)
        {
            if (!byId.TryGetValue(documentId, out var document))
                continue;

            if (language is not null &&
                !string.Equals(document.Language, language, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(document.Language, "unknown", StringComparison.OrdinalIgnoreCase))
                continue;

            lengths.TryGetValue(documentId, out var length);
            var score = 0.0;

            foreach (var group in groups)
            {
                if (!group.Postings.TryGetValue(documentId, out var termFrequency))
                    continue;

                var weighted = Bm25F.WeightedFrequency(termFrequency, _settings);
                if (weighted <= 0)
                    continue;

                score += Bm25F.Score(
                    Bm25F.Idf(stats.DocumentCount, group.DocumentFrequency),
                    weighted,
                    length,
                    stats.AverageBodyLength,
                    _settings);
            }

            if (score <= 0)
                continue;

            score += Bonuses(document, normalizedQuery, tokens, language, now);
            scored.Add((documentId, score, document));
        }

        var ordered = scored
            .OrderByDescending(item => item.Score)
            .ThenByDescending(item => item.Document.IndexedAt)
            .ThenBy(item => item.Document.Url, StringComparer.Ordinal)
            .ToList();

        var offset = (page - 1) * perPage;
        var pageIds = new List<long>();
        if (offset < ordered.Count && offset < _settings.MaxRankedDocuments)
        {
            var take = Math.Min(perPage, Math.Min(ordered.Count - offset, _settings.MaxRankedDocuments - offset));
            for (var i = 0; i < take; i++)
                pageIds.Add(ordered[offset + i].DocumentId);
        }

        var previews = await _store.GetSearchDocumentsAsync(pageIds, includeBodyPreview: true, cancellationToken: cancellationToken);
        var previewById = previews.ToDictionary(document => document.Id);
        var hits = new List<SearchHit>(pageIds.Count);

        foreach (var documentId in pageIds)
        {
            if (!previewById.TryGetValue(documentId, out var document))
                continue;

            var entry = ordered.FirstOrDefault(item => item.DocumentId == documentId);
            hits.Add(new SearchHit(
                document.Url,
                string.IsNullOrWhiteSpace(document.Title) ? document.Url : document.Title,
                SnippetBuilder.Build(document.BodyPreview, tokens),
                document.Host,
                document.Language,
                Math.Round(entry.Score, 4),
                document.IndexedAt));
        }

        return new SearchResponse(
            rawQuery,
            page,
            perPage,
            ordered.Count,
            Elapsed(started),
            corrections.Count > 0 ? string.Join(", ", corrections) : null,
            partial,
            hits);
    }

    private double Bonuses(
        SearchDocument document,
        string normalizedQuery,
        IReadOnlyList<string> tokens,
        string? language,
        DateTimeOffset now)
    {
        var score = 0.0;
        var title = TextNormalizer.Normalize(document.Title);
        var titleTokens = new HashSet<string>(Tokenizer.Tokenize(title), StringComparer.Ordinal);

        if (normalizedQuery.Length > 0 &&
            title.Length > 0 &&
            (" " + title + " ").Contains(" " + normalizedQuery + " ", StringComparison.Ordinal))
        {
            score += _settings.PhraseTitleBonus;
        }
        else if (tokens.Count > 0 && tokens.All(titleTokens.Contains))
        {
            score += _settings.AllWordsTitleBonus;
        }

        if (language is not null && string.Equals(document.Language, language, StringComparison.OrdinalIgnoreCase))
            score += _settings.LanguageBonus;

        var age = now - document.IndexedAt;
        if (age >= TimeSpan.Zero && age < _settings.FreshnessWindow)
        {
            var ratio = 1 - age.TotalSeconds / _settings.FreshnessWindow.TotalSeconds;
            score += _settings.FreshnessBonus * Math.Clamp(ratio, 0, 1);
        }

        return score;
    }

    private static HashSet<long> Intersect(IReadOnlyList<TermGroup> groups)
    {
        var ordered = groups
            .Where(group => group.DocumentFrequency > 0)
            .OrderBy(group => group.DocumentFrequency)
            .ToList();

        if (ordered.Count == 0 || ordered.Count != groups.Count)
            return new HashSet<long>();

        var result = new HashSet<long>(ordered[0].Postings.Keys);
        foreach (var group in ordered.Skip(1))
            result.IntersectWith(group.Postings.Keys);

        return result;
    }

    private static HashSet<long> Union(IReadOnlyList<TermGroup> groups)
    {
        var result = new HashSet<long>();
        foreach (var group in groups)
            result.UnionWith(group.Postings.Keys);
        return result;
    }

    private static long Elapsed(long started) =>
        (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;

    private sealed class TermGroup
    {
        public TermGroup(string term, IReadOnlyList<(long DocumentId, FieldTerm TermFrequency)> postings)
        {
            Term = term;
            Postings = new Dictionary<long, FieldTerm>(postings.Count);
            foreach (var posting in postings)
                Postings[posting.DocumentId] = posting.TermFrequency;
            DocumentFrequency = Postings.Count;
        }

        public TermGroup(string term, Dictionary<long, FieldTerm> postings)
        {
            Term = term;
            Postings = postings;
            DocumentFrequency = postings.Count;
        }

        public string Term { get; }
        public Dictionary<long, FieldTerm> Postings { get; }
        public long DocumentFrequency { get; }
    }
}
