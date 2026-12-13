using AngleSharp.Html.Parser;

namespace BrowserSearch.Api;

public sealed record WebSearchHit(string Title, string Url, string Snippet, string Host);

/// <summary>
/// Yandex is the default web fallback. The provider is isolated behind the local API,
/// so the browser chrome and address bar continue to show only the local search URL.
/// Search terms are sent to Yandex only when the local index has no results.
/// </summary>
public sealed class WebFallbackSearch
{
    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        AutomaticDecompression = System.Net.DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    private readonly HtmlParser _parser = new();

    public async Task<IReadOnlyList<WebSearchHit>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            "https://yandex.com/search/?text=" + Uri.EscapeDataString(query));
        request.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:132.0) Gecko/20100101 Firefox/132.0");
        request.Headers.Accept.ParseAdd("text/html,application/xhtml+xml");

        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync(cancellationToken);
        var document = await _parser.ParseDocumentAsync(html, cancellationToken);
        var results = new List<WebSearchHit>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Yandex changes class names periodically; inspect organic result containers first,
        // then use a conservative title-link fallback for markup variants.
        var containers = document.QuerySelectorAll(".serp-item, .Organic, [data-cid]");
        foreach (var item in containers)
        {
            var anchor = item.QuerySelector("a.OrganicTitle-Link, a.Link, h2 a, a[href]");
            Add(anchor, item);
            if (results.Count >= 10) return results;
        }

        if (results.Count == 0)
        {
            foreach (var anchor in document.QuerySelectorAll("a.OrganicTitle-Link, a.Link"))
            {
                Add(anchor, anchor.ParentElement);
                if (results.Count >= 10) break;
            }
        }

        return results;

        void Add(AngleSharp.Dom.IElement? anchor, AngleSharp.Dom.IElement? container)
        {
            var href = anchor?.GetAttribute("href");
            var title = anchor?.TextContent.Trim();
            if (string.IsNullOrWhiteSpace(href) || string.IsNullOrWhiteSpace(title)) return;
            if (!Uri.TryCreate(href, UriKind.Absolute, out var uri)) return;
            if (uri.Scheme is not ("http" or "https")) return;
            if (uri.Host.EndsWith("yandex.com", StringComparison.OrdinalIgnoreCase) ||
                uri.Host.EndsWith("yandex.ru", StringComparison.OrdinalIgnoreCase)) return;
            if (!seen.Add(uri.AbsoluteUri)) return;

            var snippet = container?.QuerySelector(".OrganicTextContentSpan, .TextContainer, .text-container, .snippet")
                ?.TextContent.Trim() ?? string.Empty;
            results.Add(new WebSearchHit(title, uri.AbsoluteUri, snippet, uri.Host));
        }
    }
}
