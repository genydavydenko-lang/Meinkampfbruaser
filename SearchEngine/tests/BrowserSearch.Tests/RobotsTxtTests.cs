using BrowserSearch.Crawl;
using Xunit;

namespace BrowserSearch.Tests;

public sealed class RobotsTxtTests
{
    [Fact]
    public void Empty_file_allows_everything()
    {
        var robots = RobotsTxt.Parse(string.Empty);
        Assert.True(robots.IsAllowed("/anything"));
    }

    [Fact]
    public void Disallow_rule_blocks_matching_path()
    {
        var robots = RobotsTxt.Parse("User-agent: *\nDisallow: /private\n");
        Assert.False(robots.IsAllowed("/private/page"));
        Assert.True(robots.IsAllowed("/public/page"));
    }

    [Fact]
    public void Empty_disallow_allows_everything()
    {
        var robots = RobotsTxt.Parse("User-agent: *\nDisallow:\n");
        Assert.True(robots.IsAllowed("/private"));
    }

    [Fact]
    public void Longest_rule_wins_and_allow_beats_disallow()
    {
        var robots = RobotsTxt.Parse("""
            User-agent: *
            Disallow: /docs
            Allow: /docs/public
            """);
        Assert.False(robots.IsAllowed("/docs/private"));
        Assert.True(robots.IsAllowed("/docs/public/page"));
    }

    [Fact]
    public void Wildcard_pattern_matches()
    {
        var robots = RobotsTxt.Parse("User-agent: *\nDisallow: /*.pdf$\n");
        Assert.False(robots.IsAllowed("/files/report.pdf"));
        Assert.True(robots.IsAllowed("/files/report.pdf.html"));
    }

    [Fact]
    public void Crawl_delay_and_sitemap_are_parsed()
    {
        var robots = RobotsTxt.Parse("""
            User-agent: *
            Crawl-delay: 2.5
            Sitemap: https://example.test/sitemap.xml
            """);
        Assert.Equal(TimeSpan.FromSeconds(2.5), robots.CrawlDelay);
        Assert.Single(robots.Sitemaps);
    }

    [Fact]
    public void Specific_user_agent_group_is_used()
    {
        var robots = RobotsTxt.Parse("""
            User-agent: *
            Disallow: /

            User-agent: BrowserSearchBot
            Disallow: /secret
            """, "browsersearchbot");

        Assert.True(robots.IsAllowed("/page"));
        Assert.False(robots.IsAllowed("/secret/page"));
    }

    [Fact]
    public void Missing_robots_file_blocks_nothing()
    {
        var robots = RobotsTxt.AllowAll;
        Assert.True(robots.IsAllowed("/page"));
    }
}
