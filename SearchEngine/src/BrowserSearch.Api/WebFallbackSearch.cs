using AngleSharp.Html.Parser;

namespace BrowserSearch.Api;

public sealed record WebSearchHit(string Title, string Url, string Snippet, string Host);

public sealed class WebFallbackSearch
{
    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        AutomaticDecompression = System.Net.DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(9)
    };

    private readonly HtmlParser _parser = new();

    public async Task<IReadOnlyList<WebSearchHit>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            "https://html.duckduckgo.com/html/?q=" + Uri.EscapeDataString(query));
        request.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0 Safari/537.36");
        request.Headers.Accept.ParseAdd("text/html,application/xhtml+xml");

        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync(cancellationToken);
        var document = await _parser.ParseDocumentAsync(html, cancellationToken);
        var results = new List<WebSearchHit>();

        foreach (var item in document.QuerySelectorAll(".result"))
        {
            var anchor = item.QuerySelector("a.result__a");
            var href = anchor?.GetAttribute("href");
            var title = anchor?.TextContent.Trim();
            if (string.IsNullOrWhiteSpace(href) || string.IsNullOrWhiteSpace(title)) continue;
            if (href.StartsWith("//", StringComparison.Ordinal)) href = "https:" + href;
            else if (href.StartsWith("/", StringComparison.Ordinal)) href = "https://duckduckgo.com" + href;
            if (!Uri.TryCreate(href, UriKind.Absolute, out var uri)) continue;

            if (uri.Host.Contains("duckduckgo.com", StringComparison.OrdinalIgnoreCase) &&
                uri.AbsolutePath.Contains("/l/", StringComparison.Ordinal))
            {
                var target = System.Web.HttpUtility.ParseQueryString(uri.Query)["uddg"];
                if (!Uri.TryCreate(target, UriKind.Absolute, out uri)) continue;
            }

            if (uri.Scheme is not ("http" or "https")) continue;
            var snippet = item.QuerySelector(".result__snippet")?.TextContent.Trim() ?? string.Empty;
            results.Add(new WebSearchHit(title, uri.AbsoluteUri, snippet, uri.Host));
            if (results.Count == 10) break;
        }

        return results;
    }
}
