using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using BrowserSearch.Core;

namespace BrowserSearch.Index;

/// <summary>Extracts title, description, main text and links from static HTML.</summary>
public sealed class TextExtractor
{
    private static readonly HashSet<string> JunkTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "ad", "ads", "advert", "advertisement", "banner", "promo", "promoted",
        "share", "sharing", "cookie", "cookies", "related", "recommended",
        "sidebar", "comment", "comments", "social", "newsletter", "subscribe"
    };

    private static readonly string[] RemovedSelectors =
    {
        "script", "style", "noscript", "svg", "iframe", "form", "nav", "header",
        "footer", "aside", "button", "select", "textarea", "template"
    };

    private readonly HtmlParser _parser = new();

    public ExtractedPage Extract(string html, Uri baseUri)
    {
        var document = _parser.ParseDocument(html);

        foreach (var element in document.QuerySelectorAll(string.Join(",", RemovedSelectors)).ToArray())
            element.Remove();

        foreach (var element in document.All.ToArray())
        {
            if (element.Parent is null)
                continue;

            if (LooksLikeJunk(element))
                element.Remove();
        }

        var title = TextNormalizer.Collapse(document.Title);
        if (string.IsNullOrWhiteSpace(title))
            title = TextNormalizer.Collapse(document.QuerySelector("h1")?.TextContent);

        var description = TextNormalizer.Collapse(
            document.QuerySelector("meta[name=description]")?.GetAttribute("content") ??
            document.QuerySelector("meta[property='og:description']")?.GetAttribute("content"));

        var robots = document.QuerySelector("meta[name=robots]")?.GetAttribute("content") ?? string.Empty;
        var noIndex = robots.Contains("noindex", StringComparison.OrdinalIgnoreCase);

        var canonicalRaw = document.QuerySelector("link[rel=canonical]")?.GetAttribute("href");
        var canonical = Resolve(baseUri, canonicalRaw);

        var root = document.QuerySelector("article") ??
                   document.QuerySelector("main") ??
                   document.QuerySelector("[role=main]") ??
                   document.Body;

        var text = TextNormalizer.Collapse(root?.TextContent);
        if (text.Length > 200_000)
            text = text[..200_000];

        var links = new List<string>();
        foreach (var anchor in document.QuerySelectorAll("a[href]"))
        {
            var resolved = Resolve(baseUri, anchor.GetAttribute("href"));
            if (resolved is not null && UrlTools.IsHttp(new Uri(resolved)))
                links.Add(resolved);
        }

        return new ExtractedPage(
            UrlTools.Canonicalize(baseUri.AbsoluteUri) ?? baseUri.AbsoluteUri,
            title,
            description,
            text,
            links,
            noIndex,
            canonical);
    }

    private static bool LooksLikeJunk(IElement element)
    {
        var classTokens = (element.ClassName ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

        foreach (var token in classTokens)
        {
            var parts = token.Split('-', '_', ':');
            foreach (var part in parts)
            {
                if (JunkTokens.Contains(part))
                    return true;
            }
        }

        var id = element.Id ?? string.Empty;
        return id.Length > 0 && JunkTokens.Contains(id.Split('-', '_')[0]);
    }

    private static string? Resolve(Uri baseUri, string? href)
    {
        if (string.IsNullOrWhiteSpace(href))
            return null;

        href = href.Trim();
        if (href.StartsWith('#') || href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ||
            href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
            href.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
            return null;

        return Uri.TryCreate(baseUri, href, out var resolved) && UrlTools.IsHttp(resolved)
            ? UrlTools.Canonicalize(resolved.AbsoluteUri)
            : null;
    }
}
