using BrowserSearch.Core;
using BrowserSearch.Index;
using BrowserSearch.Storage;
using Xunit;

namespace BrowserSearch.Tests;

public sealed class StorageTests
{
    [Fact]
    public async Task Queue_moves_job_from_pending_to_done()
    {
        using var temp = new TempDatabase();
        var store = await temp.InitAsync();

        await store.EnqueueAsync("https://example.test/a");
        Assert.Equal(1, await store.CountQueueAsync("pending"));

        var job = await store.DequeueAsync();
        Assert.NotNull(job);
        Assert.Equal("https://example.test/a", job!.Url);
        Assert.Equal(1, await store.CountQueueAsync("running"));

        await store.CompleteJobAsync(job.Id);
        Assert.Equal(1, await store.CountQueueAsync("done"));
    }

    [Fact]
    public async Task Duplicate_enqueue_is_ignored()
    {
        using var temp = new TempDatabase();
        var store = await temp.InitAsync();

        await store.EnqueueAsync("https://example.test/a");
        await store.EnqueueAsync("https://example.test/a#fragment");
        Assert.Equal(1, await store.CountQueueAsync("pending"));
    }

    [Fact]
    public async Task Indexer_writes_postings_with_field_counts()
    {
        using var temp = new TempDatabase();
        var store = await temp.InitAsync();
        var indexer = new Indexer(store);

        var page = new FetchedPage(
            "https://site.test/coffee",
            "https://site.test/coffee",
            200,
            "text/html",
            Html.Page("Coffee guide", "Coffee beans are roasted. Coffee is hot."));

        var result = await indexer.IndexAsync(page);

        Assert.Equal(IndexOutcome.Indexed, result.Outcome);
        Assert.Equal(1, await store.CountDocumentsAsync());
        Assert.True(await store.CountTermsAsync() > 0);

        var postings = await store.GetPostingsAsync("coffee");
        Assert.Single(postings);
        Assert.True(postings[0].TermFrequency.Title >= 1);
        Assert.True(postings[0].TermFrequency.Body >= 2);

        var history = await store.RecentHistoryAsync();
        Assert.Contains(history, line => line.Contains("indexed"));
    }

    [Fact]
    public async Task Same_content_is_not_indexed_twice_for_another_url()
    {
        using var temp = new TempDatabase();
        var store = await temp.InitAsync();
        var indexer = new Indexer(store);

        var html = Html.Page("Coffee guide", "Coffee beans are roasted. Coffee is hot.");
        await indexer.IndexAsync(new FetchedPage("https://site.test/a", "https://site.test/a", 200, "text/html", html));
        var second = await indexer.IndexAsync(new FetchedPage("https://site.test/b", "https://site.test/b", 200, "text/html", html));

        Assert.Equal(IndexOutcome.Duplicate, second.Outcome);
        Assert.Equal(1, await store.CountDocumentsAsync());
    }

    [Fact]
    public async Task Changed_page_replaces_old_postings()
    {
        using var temp = new TempDatabase();
        var store = await temp.InitAsync();
        var indexer = new Indexer(store);

        await indexer.IndexAsync(new FetchedPage("https://site.test/a", "https://site.test/a", 200, "text/html",
            Html.Page("First title", "unique-earlyword appears only here")));
        var second = await indexer.IndexAsync(new FetchedPage("https://site.test/a", "https://site.test/a", 200, "text/html",
            Html.Page("Second title", "completely different replacements document here")));

        Assert.Equal(IndexOutcome.Indexed, second.Outcome);
        Assert.Equal(1, await store.CountDocumentsAsync());
        Assert.Empty(await store.GetPostingsAsync("earlyword"));
        Assert.Single(await store.GetPostingsAsync("replacements"));
    }

    [Fact]
    public async Task Removing_site_can_delete_its_documents()
    {
        using var temp = new TempDatabase();
        var store = await temp.InitAsync();
        var indexer = new Indexer(store);

        await store.AddSiteAsync(new SiteRecord("site.test", true, 2, 200, 1000));
        await indexer.IndexAsync(new FetchedPage("https://site.test/a", "https://site.test/a", 200, "text/html",
            Html.Page("Page", "some useful text about coffee")));

        Assert.True(await store.RemoveSiteAsync("site.test", deleteDocuments: true));
        Assert.Equal(0, await store.CountDocumentsAsync());
        Assert.Equal(0, await store.CountTermsAsync());
    }

    [Fact]
    public async Task Non_html_response_is_skipped()
    {
        using var temp = new TempDatabase();
        var store = await temp.InitAsync();
        var indexer = new Indexer(store);

        var result = await indexer.IndexAsync(new FetchedPage("https://site.test/a.pdf", "https://site.test/a.pdf", 200, "application/pdf", "%PDF"));
        Assert.Equal(IndexOutcome.Skipped, result.Outcome);
    }
}
