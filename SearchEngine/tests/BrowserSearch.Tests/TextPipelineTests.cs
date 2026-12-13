using BrowserSearch.Index;
using Xunit;

namespace BrowserSearch.Tests;

public sealed class TextPipelineTests
{
    [Fact]
    public void Extractor_keeps_main_text_and_drops_navigation()
    {
        var html = """
            <html><head>
              <title>  Coffee guide  </title>
              <meta name="description" content="All about coffee">
            </head><body>
              <nav><a href="/menu">Menu</a></nav>
              <article><h1>Coffee</h1><p>Beans are roasted.</p><a href="/docs/grind">Grind</a></article>
              <div class="ad-banner">Buy now</div>
              <footer>Footer links</footer>
            </body></html>
            """;

        var page = new TextExtractor().Extract(html, new Uri("https://site.test/docs/a"));

        Assert.Equal("Coffee guide", page.Title);
        Assert.Equal("All about coffee", page.Description);
        Assert.Contains("Beans are roasted.", page.Text);
        Assert.DoesNotContain("Menu", page.Text);
        Assert.DoesNotContain("Buy now", page.Text);
        Assert.DoesNotContain("Footer links", page.Text);
        Assert.Contains("https://site.test/docs/grind", page.Links);
        Assert.False(page.NoIndex);
    }

    [Fact]
    public void Extractor_reads_noindex()
    {
        var html = "<html><head><meta name=\"robots\" content=\"noindex,nofollow\"><title>x</title></head><body>text</body></html>";
        var page = new TextExtractor().Extract(html, new Uri("https://site.test/"));
        Assert.True(page.NoIndex);
    }

    [Fact]
    public void Normalizer_lowercases_and_folds_yo()
    {
        Assert.Equal("еж и еж", TextNormalizer.Normalize("ЁЖ  и\u00A0ёж"));
    }

    [Fact]
    public void Tokenizer_splits_unicode_and_skips_short_tokens()
    {
        var tokens = Tokenizer.Tokenize("кофе, tea a 42!");
        Assert.Contains("кофе", tokens);
        Assert.Contains("tea", tokens);
        Assert.Contains("42", tokens);
        Assert.DoesNotContain("a", tokens);
    }

    [Fact]
    public void Language_detector_separates_russian_and_english()
    {
        Assert.Equal("ru", LanguageDetector.Detect("это довольно длинный русский текст для проверки языка"));
        Assert.Equal("en", LanguageDetector.Detect("this is a fairly long english text used to check the detector"));
        Assert.Equal("unknown", LanguageDetector.Detect("abc"));
    }

    [Fact]
    public void Simhash_is_stable_and_detects_identical_text()
    {
        var first = SimHash.Compute(Tokenizer.Tokenize("coffee beans roasted daily"));
        var second = SimHash.Compute(Tokenizer.Tokenize("coffee beans roasted daily"));
        var other = SimHash.Compute(Tokenizer.Tokenize("python documentation for developers"));

        Assert.Equal(0, SimHash.HammingDistance(first, second));
        Assert.True(SimHash.HammingDistance(first, other) > 3);
    }

    [Fact]
    public void Url_text_is_normalized_for_the_url_field()
    {
        Assert.Equal("site.test docs coffee", TextNormalizer.UrlText("https://site.test/docs/coffee"));
    }
}
