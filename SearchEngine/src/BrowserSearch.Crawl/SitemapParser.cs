using System.Xml.Linq;

namespace BrowserSearch.Crawl;

public sealed record SitemapParseResult(IReadOnlyList<string> Urls, IReadOnlyList<string> Sitemaps);

public static class SitemapParser
{
    public static SitemapParseResult Parse(string xml)
    {
        var urls = new List<string>();
        var sitemaps = new List<string>();

        if (string.IsNullOrWhiteSpace(xml))
            return new SitemapParseResult(urls, sitemaps);

        XDocument document;
        try
        {
            document = XDocument.Parse(xml, LoadOptions.None);
        }
        catch (System.Xml.XmlException)
        {
            return new SitemapParseResult(urls, sitemaps);
        }

        var root = document.Root;
        if (root is null)
            return new SitemapParseResult(urls, sitemaps);

        var isIndex = root.Name.LocalName.Equals("sitemapindex", StringComparison.OrdinalIgnoreCase);
        var entryName = isIndex ? "sitemap" : "url";

        foreach (var entry in root.Elements().Where(e => e.Name.LocalName.Equals(entryName, StringComparison.OrdinalIgnoreCase)))
        {
            var loc = entry.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("loc", StringComparison.OrdinalIgnoreCase))?.Value.Trim();
            if (string.IsNullOrWhiteSpace(loc))
                continue;

            if (isIndex)
                sitemaps.Add(loc);
            else
                urls.Add(loc);
        }

        return new SitemapParseResult(urls, sitemaps);
    }
}
