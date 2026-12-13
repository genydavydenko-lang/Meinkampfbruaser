using System.Diagnostics;
using BrowserSearch.Core;
using BrowserSearch.Index;
using BrowserSearch.Storage;

namespace BrowserSearch.Crawl;

/// <summary>Queue-driven crawler. Runs in the backend process only, never in the browser.</summary>
public sealed class Crawler
{
    private readonly SqliteStore _store;
    private readonly IPageFetcher _fetcher;
    private readonly Indexer _indexer;
    private readonly RobotsService _robots;
    private readonly CrawlPolicy _policy;
    private readonly Action<string>? _log;

    private readonly Dictionary<string, DateTimeOffset> _hostSlots = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _hostCounts = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();

    private int _fetched;
    private int _indexed;
    private int _skipped;
    private int _failed;
    private bool _limitReached;
    private volatile bool _pauseRequested;

    public Crawler(
        SqliteStore store,
        IPageFetcher fetcher,
        Indexer indexer,
        CrawlPolicy policy,
        RobotsService? robots = null,
        Action<string>? log = null)
    {
        _store = store;
        _fetcher = fetcher;
        _indexer = indexer;
        _policy = policy;
        _robots = robots ?? new RobotsService(fetcher);
        _log = log;
    }

    public void RequestPause() => _pauseRequested = true;

    public void Resume() => _pauseRequested = false;

    public async Task<CrawlRunResult> RunAsync(CancellationToken cancellationToken = default)
    {
        await _store.ResetRunningJobsAsync(cancellationToken);
        await _store.SetSettingAsync("crawl.state", "running", cancellationToken);

        var workers = new Task[Math.Max(1, _policy.ConcurrentFetches)];
        for (var i = 0; i < workers.Length; i++)
            workers[i] = Task.Run(() => WorkerAsync(cancellationToken), cancellationToken);

        await Task.WhenAll(workers);

        await _store.SetSettingAsync("crawl.state", _limitReached ? "limit" : "idle", cancellationToken);
        _log?.Invoke($"crawl finished: fetched={_fetched} indexed={_indexed} skipped={_skipped} failed={_failed} limit={_limitReached}");

        return new CrawlRunResult(_fetched, _indexed, _skipped, _failed, _limitReached);
    }

    private async Task WorkerAsync(CancellationToken cancellationToken)
    {
        var idleRounds = 0;

        while (!cancellationToken.IsCancellationRequested && !_pauseRequested)
        {
            if (_limitReached)
                return;

            if (await _store.CountDocumentsAsync(cancellationToken) >= _policy.MaxTotalDocuments)
            {
                _limitReached = true;
                _log?.Invoke($"document limit reached: {_policy.MaxTotalDocuments}");
                return;
            }

            var job = await _store.DequeueAsync(cancellationToken);
            if (job is null)
            {
                if (++idleRounds >= 5)
                    return;

                await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
                continue;
            }

            idleRounds = 0;

            try
            {
                await ProcessAsync(job, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _failed);
                _log?.Invoke($"job failed: {job.Url}: {ex.Message}");
                await _store.FailJobAsync(job.Id, ex.Message, cancellationToken: cancellationToken);
            }
        }
    }

    private async Task ProcessAsync(CrawlJob job, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(job.Url, UriKind.Absolute, out var uri) || !UrlTools.IsHttp(uri))
        {
            await SkipAsync(job, "not an http url", cancellationToken);
            return;
        }

        if (job.Depth > _policy.MaxDepth)
        {
            await SkipAsync(job, "depth limit", cancellationToken);
            return;
        }

        if (UrlTools.LooksPrivate(job.Url))
        {
            await SkipAsync(job, "private page", cancellationToken);
            return;
        }

        if (await HostCountAsync(uri.Host, cancellationToken) >= _policy.MaxPagesPerSite)
        {
            await SkipAsync(job, "page limit for host", cancellationToken);
            return;
        }

        var rules = _policy.RespectRobots
            ? await _robots.GetAsync(uri.Host, cancellationToken)
            : RobotsTxt.AllowAll;

        if (!rules.IsAllowed(uri.PathAndQuery))
        {
            await SkipAsync(job, "robots.txt", cancellationToken);
            return;
        }

        var delay = _policy.MinDelayPerHost;
        if (rules.CrawlDelay is { } robotsDelay && robotsDelay > delay)
            delay = robotsDelay;

        await WaitForHostSlotAsync(uri.Host, delay, cancellationToken);

        var stopwatch = Stopwatch.StartNew();
        var page = await _fetcher.FetchAsync(job.Url, cancellationToken);
        stopwatch.Stop();

        if (page is null)
        {
            Interlocked.Increment(ref _failed);
            await _store.FailJobAsync(job.Id, "fetch failed", cancellationToken: cancellationToken);
            return;
        }

        Interlocked.Increment(ref _fetched);
        await _store.InsertHistoryAsync(page.RequestedUrl, "fetched", page.StatusCode, stopwatch.ElapsedMilliseconds, null, cancellationToken);

        if (page.StatusCode is < 200 or >= 300)
        {
            await SkipAsync(job, "http " + page.StatusCode, cancellationToken);
            return;
        }

        var result = await _indexer.IndexAsync(page, cancellationToken);
        switch (result.Outcome)
        {
            case IndexOutcome.Indexed:
                Interlocked.Increment(ref _indexed);
                IncrementHostCount(uri.Host);
                break;
            case IndexOutcome.Duplicate:
                Interlocked.Increment(ref _skipped);
                await _store.InsertHistoryAsync(job.Url, "duplicate", page.StatusCode, stopwatch.ElapsedMilliseconds, "near-duplicate document", cancellationToken);
                break;
            case IndexOutcome.Skipped:
                Interlocked.Increment(ref _skipped);
                break;
            default:
                break;
        }

        if (job.Depth < _policy.MaxDepth)
        {
            foreach (var link in result.Page.Links)
            {
                if (!UrlTools.SameHost(link, job.Url) || UrlTools.LooksPrivate(link))
                    continue;

                await _store.EnqueueAsync(link, job.Depth + 1, 0, cancellationToken);
            }
        }

        await _store.CompleteJobAsync(job.Id, cancellationToken);
    }

    private async Task SkipAsync(CrawlJob job, string reason, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _skipped);
        _log?.Invoke($"skip {job.Url}: {reason}");
        await _store.SkipJobAsync(job.Id, reason, cancellationToken);
    }

    private async Task<int> HostCountAsync(string host, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_hostCounts.TryGetValue(host, out var known))
                return known;
        }

        var count = (int)await _store.CountHostDocumentsAsync(host, cancellationToken);
        IncrementHostCount(host, count);
        return count;
    }

    private void IncrementHostCount(string host, int by = 1)
    {
        lock (_gate)
        {
            _hostCounts.TryGetValue(host, out var current);
            _hostCounts[host] = current + by;
        }
    }

    private async Task WaitForHostSlotAsync(string host, TimeSpan delay, CancellationToken cancellationToken)
    {
        DateTimeOffset slot;

        lock (_gate)
        {
            var now = DateTimeOffset.UtcNow;
            if (!_hostSlots.TryGetValue(host, out var last) || last < now)
                last = now;

            slot = last;
            _hostSlots[host] = last + delay;
        }

        var wait = slot - DateTimeOffset.UtcNow;
        if (wait > TimeSpan.Zero)
            await Task.Delay(wait, cancellationToken);
    }
}
