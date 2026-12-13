using System.Collections.Concurrent;
using BrowserSearch.Core;

namespace BrowserSearch.Crawl;

/// <summary>Fetches and caches robots.txt. Fails closed when the file cannot be read.</summary>
public sealed class RobotsService
{
    private sealed record CacheEntry(RobotsTxt Rules, DateTimeOffset FetchedAt);

    private readonly IPageFetcher _fetcher;
    private readonly TimeProvider _clock;
    private readonly TimeSpan _ttl;
    private readonly ConcurrentDictionary<string, CacheEntry> _cache = new(StringComparer.OrdinalIgnoreCase);

    public RobotsService(IPageFetcher fetcher, TimeProvider? clock = null, TimeSpan? ttl = null)
    {
        _fetcher = fetcher;
        _clock = clock ?? TimeProvider.System;
        _ttl = ttl ?? TimeSpan.FromHours(24);
    }

    public async Task<RobotsTxt> GetAsync(string host, CancellationToken cancellationToken = default)
    {
        var key = host.ToLowerInvariant();
        if (_cache.TryGetValue(key, out var cached) && _clock.GetUtcNow() - cached.FetchedAt < _ttl)
            return cached.Rules;

        RobotsTxt rules;
        try
        {
            var page = await _fetcher.FetchAsync("https://" + key + "/robots.txt", cancellationToken);

            if (page is null)
                rules = RobotsTxt.BlockAll;
            else if (page.StatusCode is 404 or 410 or 401 or 403)
                rules = RobotsTxt.AllowAll;
            else if (page.StatusCode is < 200 or >= 300)
                rules = RobotsTxt.BlockAll;
            else
                rules = RobotsTxt.Parse(page.Body);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            rules = RobotsTxt.BlockAll;
        }

        _cache[key] = new CacheEntry(rules, _clock.GetUtcNow());
        return rules;
    }

    public async Task<bool> IsAllowedAsync(Uri url, CancellationToken cancellationToken = default)
    {
        var rules = await GetAsync(url.Host, cancellationToken);
        return rules.IsAllowed(url.PathAndQuery);
    }
}
