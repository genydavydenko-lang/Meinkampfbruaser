using System.Net;
using System.Net.Http.Headers;
using System.Text;
using BrowserSearch.Core;

namespace BrowserSearch.Crawl;

/// <summary>Small HTTP fetcher: manual redirects, body limit, retries on 429/5xx.</summary>
public sealed class HttpPageFetcher : IPageFetcher, IDisposable
{
    private readonly HttpClient _client;
    private readonly CrawlPolicy _policy;
    private readonly int _maxAttempts;
    private readonly TimeSpan[] _retryDelays;

    public HttpPageFetcher(CrawlPolicy policy, HttpMessageHandler? handler = null, int maxAttempts = 3, TimeSpan[]? retryDelays = null)
    {
        _policy = policy;
        _maxAttempts = Math.Max(1, maxAttempts);
        _retryDelays = retryDelays ?? new[] { TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(8) };

        handler ??= new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(10),
            AllowAutoRedirect = false,
            MaxConnectionsPerServer = 2
        };

        _client = new HttpClient(handler)
        {
            Timeout = policy.RequestTimeout
        };
        _client.DefaultRequestHeaders.UserAgent.ParseAdd(policy.UserAgent);
        _client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
        _client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xhtml+xml"));
        _client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xml", 0.9));
    }

    public async Task<FetchedPage?> FetchAsync(string url, CancellationToken cancellationToken)
    {
        var current = url;

        for (var attempt = 0; attempt < _maxAttempts; attempt++)
        {
            try
            {
                var result = await FollowAsync(current, cancellationToken);
                if (result is null)
                    return null;

                if (attempt < _maxAttempts - 1 && (result.StatusCode == 429 || result.StatusCode >= 500))
                {
                    await Task.Delay(_retryDelays[Math.Min(attempt, _retryDelays.Length - 1)], cancellationToken);
                    continue;
                }

                return result;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception) when (attempt < _maxAttempts - 1)
            {
                await Task.Delay(_retryDelays[Math.Min(attempt, _retryDelays.Length - 1)], cancellationToken);
            }
            catch (Exception)
            {
                return null;
            }
        }

        return null;
    }

    private async Task<FetchedPage?> FollowAsync(string startUrl, CancellationToken cancellationToken)
    {
        var current = startUrl;

        for (var hop = 0; hop <= _policy.MaxRedirects; hop++)
        {
            if (!Uri.TryCreate(current, UriKind.Absolute, out var uri) || !UrlTools.IsHttp(uri))
                return null;

            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            var status = (int)response.StatusCode;

            if (status is 301 or 302 or 303 or 307 or 308)
            {
                var location = response.Headers.Location;
                if (location is null)
                    return null;
                current = location.IsAbsoluteUri ? location.AbsoluteUri : new Uri(uri, location).AbsoluteUri;
                continue;
            }

            var body = string.Empty;
            if (response.Content is not null)
                body = await ReadBodyAsync(response.Content, cancellationToken);

            return new FetchedPage(
                startUrl,
                uri.AbsoluteUri,
                status,
                response.Content?.Headers.ContentType?.MediaType,
                body,
                response.Headers.ETag?.Tag);
        }

        return null;
    }

    private async Task<string> ReadBodyAsync(HttpContent content, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        long total = 0;

        while (total < _policy.MaxBodyBytes)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken);
            if (read == 0)
                break;

            var allowed = (int)Math.Min(read, _policy.MaxBodyBytes - total);
            buffer.Write(chunk, 0, allowed);
            total += allowed;
        }

        var charset = content.Headers.ContentType?.CharSet?.Trim('"');
        var encoding = Encoding.UTF8;
        if (!string.IsNullOrWhiteSpace(charset))
        {
            try
            {
                encoding = Encoding.GetEncoding(charset);
            }
            catch (ArgumentException)
            {
                encoding = Encoding.UTF8;
            }
        }

        return encoding.GetString(buffer.ToArray());
    }

    public void Dispose() => _client.Dispose();
}
