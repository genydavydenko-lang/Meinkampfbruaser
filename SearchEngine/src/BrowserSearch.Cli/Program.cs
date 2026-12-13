using BrowserSearch.Core;
using BrowserSearch.Crawl;
using BrowserSearch.Index;
using BrowserSearch.Storage;

var command = args.Length > 0 ? args[0].ToLowerInvariant() : "help";
var options = ParseOptions(args.Skip(1));
var dbPath = options.GetValueOrDefault("db") ?? SqliteStore.DefaultDbPath();

if (command == "help")
{
    Console.WriteLine("""
        browsersearch <command> [--db <path>]

          seed   add the 12 start sites and their sitemap URLs to the queue
                 --host <host>     seed only one site
          crawl  run the crawler until the queue is empty or a limit is hit
          index  seed the start sites, then crawl and build the local index
                 --max-docs 2000  --workers 2  --depth 2  --delay-ms 1000
                 --sitemap-urls 200  --host <host>
          stats  document, term and queue counts
          sites  list configured sites
        """);
    return 0;
}

var store = new SqliteStore(dbPath);
await store.InitializeAsync();

switch (command)
{
    case "seed":
        return await SeedAsync();
    case "crawl":
        return await CrawlAsync();
    case "index":
    {
        var seedResult = await SeedAsync();
        return seedResult == 0 ? await CrawlAsync() : seedResult;
    }
    case "stats":
        return await StatsAsync();
    case "sites":
        foreach (var site in await store.ListSitesAsync())
            Console.WriteLine($"{site.Host} enabled={site.Enabled} depth={site.MaxDepth} pages={site.MaxPages}");
        return 0;
    default:
        Console.Error.WriteLine($"unknown command: {command}");
        return 1;
}

async Task<int> SeedAsync()
{
    var policy = BuildPolicy();
    using var fetcher = new HttpPageFetcher(policy);
    var robots = new RobotsService(fetcher);
    var seeder = new CrawlSeeder(store, fetcher, robots, policy, Console.WriteLine);

    var hosts = options.TryGetValue("host", out var only) && !string.IsNullOrWhiteSpace(only)
        ? new[] { only }
        : StartSites.All;

    foreach (var host in hosts)
        await seeder.SeedAsync(new SiteRecord(host, true, policy.MaxDepth, policy.MaxPagesPerSite, (int)policy.MinDelayPerHost.TotalMilliseconds));

    Console.WriteLine("seeded " + hosts.Length + " sites");
    return 0;
}

async Task<int> CrawlAsync()
{
    var policy = BuildPolicy();
    using var fetcher = new HttpPageFetcher(policy);
    var robots = new RobotsService(fetcher);
    var indexer = new Indexer(store);
    var crawler = new Crawler(store, fetcher, indexer, policy, robots, Console.WriteLine);

    using var cancellation = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        crawler.RequestPause();
        cancellation.Cancel();
    };

    var result = await crawler.RunAsync(cancellation.Token);
    Console.WriteLine($"fetched={result.Fetched} indexed={result.Indexed} skipped={result.Skipped} failed={result.Failed} limit={result.LimitReached}");
    Console.WriteLine("documents in index: " + await store.CountDocumentsAsync());
    return 0;
}

async Task<int> StatsAsync()
{
    Console.WriteLine($"db: {store.DatabasePath}");
    Console.WriteLine($"documents: {await store.CountDocumentsAsync()}");
    Console.WriteLine($"terms: {await store.CountTermsAsync()}");
    Console.WriteLine($"pending: {await store.CountQueueAsync("pending")}");
    Console.WriteLine($"done: {await store.CountQueueAsync("done")}");
    Console.WriteLine($"failed: {await store.CountQueueAsync("failed")}");
    Console.WriteLine($"skipped: {await store.CountQueueAsync("skipped")}");

    foreach (var line in await store.RecentHistoryAsync(10))
        Console.WriteLine("  " + line);

    return 0;
}

CrawlPolicy BuildPolicy() => new()
{
    MaxTotalDocuments = IntOption("max-docs", 2000),
    ConcurrentFetches = IntOption("workers", 2),
    MaxDepth = IntOption("depth", 2),
    MinDelayPerHost = TimeSpan.FromMilliseconds(IntOption("delay-ms", 1000)),
    MaxPagesPerSite = IntOption("max-pages", 200),
    MaxSitemapUrlsPerSite = IntOption("sitemap-urls", 200)
};

int IntOption(string name, int fallback) =>
    options.TryGetValue(name, out var value) && int.TryParse(value, out var parsed) ? parsed : fallback;

static Dictionary<string, string> ParseOptions(IEnumerable<string> values)
{
    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    string? pending = null;

    foreach (var value in values)
    {
        if (value.StartsWith("--", StringComparison.Ordinal))
        {
            var name = value[2..];
            var equals = name.IndexOf('=');
            if (equals > 0)
            {
                result[name[..equals]] = name[(equals + 1)..];
                pending = null;
            }
            else
            {
                pending = name;
                result[pending] = "true";
            }
            continue;
        }

        if (pending is not null)
            result[pending] = value;

        pending = null;
    }

    return result;
}

internal static class StartSites
{
    public static readonly string[] All =
    {
        "ru.wikipedia.org",
        "en.wikipedia.org",
        "developer.mozilla.org",
        "learn.microsoft.com",
        "docs.python.org",
        "docs.github.com",
        "www.rfc-editor.org",
        "www.w3.org",
        "www.loc.gov",
        "www.gutenberg.org",
        "archive.org",
        "www.nasa.gov"
    };
}
