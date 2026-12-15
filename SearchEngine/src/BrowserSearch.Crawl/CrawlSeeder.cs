using BrowserSearch.Core;
using BrowserSearch.Storage;

namespace BrowserSearch.Crawl;

/// <summary>Adds a site, its root URL and the URLs from its robots.txt sitemaps.</summary>
public sealed class CrawlSeeder
{
    private readonly SqliteStore _store;
    private readonly IPageFetcher _fetcher;
    private readonly RobotsService _robots;
    private readonly CrawlPolicy _policy;
    private readonly Action<string>? _log;

    public CrawlSeeder(SqliteStore store, IPageFetcher fetcher, RobotsService robots, CrawlPolicy policy, Action<string>? log = null)
    {
        _store = store;
        _fetcher = fetcher;
        _robots = robots;
        _policy = policy;
        _log = log;
    }

    public async Task SeedAsync(SiteRecord site, CancellationToken cancellationToken = default)
    {
        await _store.AddSiteAsync(site, cancellationToken);

        var host = site.Host.Trim().ToLowerInvariant();
        await _store.EnqueueAsync("https://" + host + "/", 0, 10, cancellationToken);

        var rules = await _robots.GetAsync(host, cancellationToken);
        var sitemapBudget = _policy.MaxSitemapUrlsPerSite;

        foreach (var sitemapUrl in rules.Sitemaps.Take(5))
        {
            if (sitemapBudget <= 0)
                break;

            var page = await _fetcher.FetchAsync(sitemapUrl, cancellationToken);
            if (page is null || page.StatusCode is < 200 or >= 300)
            {
                _log?.Invoke($"sitemap skipped: {sitemapUrl}");
                continue;
            }

            var parsed = SitemapParser.Parse(page.Body);
            foreach (var url in parsed.Urls)
            {
                if (sitemapBudget-- <= 0)
                    break;
                await _store.EnqueueAsync(url, 0, 5, cancellationToken);
            }

            foreach (var nested in parsed.Sitemaps.Take(3))
            {
                var nestedPage = await _fetcher.FetchAsync(nested, cancellationToken);
                if (nestedPage is null || nestedPage.StatusCode is < 200 or >= 300)
                    continue;

                foreach (var url in SitemapParser.Parse(nestedPage.Body).Urls)
                {
                    if (sitemapBudget-- <= 0)
                        break;
                    await _store.EnqueueAsync(url, 0, 5, cancellationToken);
                }
            }
        }

        _log?.Invoke($"seeded {host}: {rules.Sitemaps.Count} sitemap(s)");
    }
}
