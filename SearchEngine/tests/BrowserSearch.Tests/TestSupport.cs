using BrowserSearch.Core;
using BrowserSearch.Index;
using BrowserSearch.Storage;

namespace BrowserSearch.Tests;

internal sealed class TempDatabase : IDisposable
{
    public TempDatabase()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "browsersearch-tests-" + Guid.NewGuid().ToString("N") + ".db");
        Store = new SqliteStore(Path);
    }

    public string Path { get; }
    public SqliteStore Store { get; }

    public async Task<SqliteStore> InitAsync()
    {
        await Store.InitializeAsync();
        return Store;
    }

    public void Dispose()
    {
        try
        {
            if (File.Exists(Path))
                File.Delete(Path);
            var wal = Path + "-wal";
            if (File.Exists(wal))
                File.Delete(wal);
            var shm = Path + "-shm";
            if (File.Exists(shm))
                File.Delete(shm);
        }
        catch (IOException)
        {
            // Temporary test file; ignore cleanup failures.
        }
    }
}

internal sealed class FakeFetcher : IPageFetcher
{
    public Dictionary<string, FetchedPage> Pages { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Requests { get; } = new();

    public FakeFetcher Add(string url, string html, int status = 200, string contentType = "text/html; charset=utf-8")
    {
        Pages[url] = new FetchedPage(url, url, status, contentType, html);
        return this;
    }

    public FakeFetcher AddRobots(string host, string body, int status = 200)
    {
        Pages["https://" + host + "/robots.txt"] = new FetchedPage(
            "https://" + host + "/robots.txt", "https://" + host + "/robots.txt", status, "text/plain", body);
        return this;
    }

    public Task<FetchedPage?> FetchAsync(string url, CancellationToken cancellationToken)
    {
        Requests.Add(url);
        return Task.FromResult(Pages.TryGetValue(url, out var page) ? page : null);
    }
}

internal static class SearchFixture
{
    /// <summary>Minimal page: no h1 and no nav, so title text is not repeated in the body.</summary>
    public static string Raw(string title, string text) =>
        $"<!doctype html><html><head><title>{title}</title></head><body><main><p>{text}</p></main></body></html>";

    public static async Task<SqliteStore> SeedAsync(
        TempDatabase temp,
        params (string Url, string Title, string Text)[] documents)
    {
        var store = await temp.InitAsync();
        var indexer = new Indexer(store);

        foreach (var (url, title, text) in documents)
        {
            var page = new FetchedPage(url, url, 200, "text/html; charset=utf-8", Raw(title, text));
            var result = await indexer.IndexAsync(page);
            if (result.Outcome != IndexOutcome.Indexed)
                throw new InvalidOperationException($"test document was not indexed: {url} ({result.Outcome})");
        }

        return store;
    }
}

internal static class Html
{
    public static string Page(string title, string body, params string[] links)
    {
        var anchors = string.Concat(links.Select(l => $"<a href=\"{l}\">link</a>"));
        return $"""
            <!doctype html>
            <html><head><title>{title}</title>
            <meta name="description" content="{title} description">
            </head><body>
            <nav><a href="/menu">Menu</a></nav>
            <article><h1>{title}</h1><p>{body}</p>{anchors}</article>
            <footer>footer text</footer>
            </body></html>
            """;
    }
}
