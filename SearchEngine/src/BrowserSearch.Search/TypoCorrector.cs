using BrowserSearch.Core;

namespace BrowserSearch.Search;

/// <summary>Typo suggestions from a cached BK-tree over the term dictionary.</summary>
public sealed class TypoCorrector
{
    private readonly Storage.SqliteStore _store;
    private readonly TimeSpan _maxAge;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private BkTree? _tree;
    private long _termCount = -1;
    private DateTimeOffset _builtAt;

    public TypoCorrector(Storage.SqliteStore store, TimeSpan? maxAge = null)
    {
        _store = store;
        _maxAge = maxAge ?? TimeSpan.FromMinutes(5);
    }

    /// <summary>1 edit for 3–5 letters, 2 edits for 6 or more, 0 for shorter words.</summary>
    public static int MaxDistanceFor(string term) => term.Length switch
    {
        <= 2 => 0,
        <= 5 => 1,
        _ => 2
    };

    public async Task<IReadOnlyList<string>> SuggestAsync(string term, CancellationToken cancellationToken = default)
    {
        var maxDistance = MaxDistanceFor(term);
        if (maxDistance == 0)
            return Array.Empty<string>();

        var tree = await GetTreeAsync(cancellationToken);
        if (tree is null)
            return Array.Empty<string>();

        return tree.Search(term, maxDistance)
            .OrderByDescending(candidate => candidate.DocCount)
            .ThenBy(candidate => candidate.Distance)
            .ThenBy(candidate => candidate.Term, StringComparer.Ordinal)
            .Take(3)
            .Select(candidate => candidate.Term)
            .ToArray();
    }

    private async Task<BkTree?> GetTreeAsync(CancellationToken cancellationToken)
    {
        var termCount = await _store.CountTermsAsync(cancellationToken);
        if (IsFresh(termCount))
            return _tree;

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (IsFresh(termCount))
                return _tree;

            if (termCount == 0)
            {
                _tree = null;
                _termCount = 0;
                _builtAt = DateTimeOffset.UtcNow;
                return null;
            }

            var entries = await _store.GetDictionaryAsync(cancellationToken: cancellationToken);
            _tree = new BkTree(entries);
            _termCount = termCount;
            _builtAt = DateTimeOffset.UtcNow;
            return _tree;
        }
        finally
        {
            _gate.Release();
        }
    }

    private bool IsFresh(long termCount) =>
        _tree is not null && termCount == _termCount && DateTimeOffset.UtcNow - _builtAt < _maxAge;
}
