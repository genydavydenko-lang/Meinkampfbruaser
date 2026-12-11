using BrowserSearch.Core;
using BrowserSearch.Crawl;
using BrowserSearch.Index;
using Xunit;

namespace BrowserSearch.Tests;

public sealed class CrawlerTests
{
    private static CrawlPolicy TestPolicy(int depth = 1, int maxDocs = 100) => new()
    {
        MaxDepth = depth,
        MaxTotalDocuments = maxDocs,
        ConcurrentFetches = 1,
        MinDelayPerHost = TimeSpan.Zero,
        MaxPagesPerSite = 100
    };

    private static FakeFetcher BuildSite()
    {
        var fetcher = new FakeFetcher();
        fetcher.AddRobots("site.test", "User-agent: *\nDisallow: /private\n");
        fetcher.Add("https://site.test/", Html.Page("Home", "welcome to the home page", "/a", "/b", "/private", "https://other.test/x"));
        fetcher.Add("https://site.test/a", Html.Page("Alpha", "alpha document about coffee and tea", "/deep"));
        fetcher.Add("https://site.test/b", Html.Page("Beta", "beta document about coffee beans"));
        fetcher.Add("https://site.test/private", Html.Page("Private", "this page is blocked by robots"));
        fetcher.Add("https://site.test/deep", Html.Page("Deep", "deep page only reachable at depth two"));
        fetcher.Add("https://other.test/x", Html.Page("Other", "external site page"));
        return fetcher;
    }

    [Fact]
    public async Task Crawl_indexes_pages_and_respects_robots_and_depth()
    {
        using var temp = new TempDatabase();
        var store = await temp.InitAsync();
        var fetcher = BuildSite();

        await store.EnqueueAsync("https://site.test/");

        var crawler = new Crawler(store, fetcher, new Indexer(store), TestPolicy());
        var result = await crawler.RunAsync();

        Assert.Equal(3, await store.CountDocumentsAsync());
        Assert.Equal(3, result.Indexed);
        Assert.DoesNotContain("https://site.test/private", fetcher.Requests);
        Assert.DoesNotContain("https://site.test/deep", fetcher.Requests);
        Assert.DoesNotContain("https://other.test/x", fetcher.Requests);
        Assert.Contains("https://site.test/robots.txt", fetcher.Requests);
    }

    [Fact]
    public async Task Crawl_stops_at_document_limit()
    {
        using var temp = new TempDatabase();
        var store = await temp.InitAsync();
        var fetcher = BuildSite();

        await store.EnqueueAsync("https://site.test/");

        var crawler = new Crawler(store, fetcher, new Indexer(store), TestPolicy(maxDocs: 2));
        var result = await crawler.RunAsync();

        Assert.Equal(2, await store.CountDocumentsAsync());
        Assert.True(result.LimitReached);
    }

    [Fact]
    public async Task Private_pages_are_skipped()
    {
        using var temp = new TempDatabase();
        var store = await temp.InitAsync();
        var fetcher = BuildSite();

        await store.EnqueueAsync("https://site.test/login");
        await store.EnqueueAsync("https://site.test/signin?next=/");

        var crawler = new Crawler(store, fetcher, new Indexer(store), TestPolicy());
        await crawler.RunAsync();

        Assert.DoesNotContain(fetcher.Requests, r => r.Contains("login") || r.Contains("signin"));
        Assert.Equal(2, await store.CountQueueAsync("skipped"));
    }

    [Fact]
    public async Task Pause_after_run_stops_new_jobs()
    {
        using var temp = new TempDatabase();
        var store = await temp.InitAsync();
        var fetcher = BuildSite();

        await store.EnqueueAsync("https://site.test/");

        var crawler = new Crawler(store, fetcher, new Indexer(store), TestPolicy());
        crawler.RequestPause();
        await crawler.RunAsync();

        Assert.Equal(0, await store.CountDocumentsAsync());
        Assert.Equal(1, await store.CountQueueAsync("pending"));
    }
}
