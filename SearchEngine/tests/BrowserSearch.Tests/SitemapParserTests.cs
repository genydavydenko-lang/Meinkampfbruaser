using BrowserSearch.Crawl;
using Xunit;

namespace BrowserSearch.Tests;

public sealed class SitemapParserTests
{
    [Fact]
    public void Urlset_is_parsed()
    {
        var xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
              <url><loc>https://example.test/a</loc></url>
              <url><loc>https://example.test/b</loc></url>
            </urlset>
            """;

        var result = SitemapParser.Parse(xml);
        Assert.Equal(new[] { "https://example.test/a", "https://example.test/b" }, result.Urls);
        Assert.Empty(result.Sitemaps);
    }

    [Fact]
    public void Sitemap_index_is_parsed()
    {
        var xml = """
            <sitemapindex xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
              <sitemap><loc>https://example.test/sitemap-1.xml</loc></sitemap>
            </sitemapindex>
            """;

        var result = SitemapParser.Parse(xml);
        Assert.Empty(result.Urls);
        Assert.Single(result.Sitemaps);
    }

    [Fact]
    public void Broken_xml_returns_empty_result()
    {
        var result = SitemapParser.Parse("<urlset><url>");
        Assert.Empty(result.Urls);
    }
}
