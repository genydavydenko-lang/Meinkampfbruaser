using BrowserSearch.Core;
using BrowserSearch.Search;
using Xunit;

namespace BrowserSearch.Tests;

public sealed class SearchTests
{
    [Fact]
    public void Field_weights_follow_the_agreed_order()
    {
        var settings = new Bm25Settings();
        var title = Bm25F.WeightedFrequency(new FieldTerm(1, 0, 0, 0), settings);
        var url = Bm25F.WeightedFrequency(new FieldTerm(0, 1, 0, 0), settings);
        var description = Bm25F.WeightedFrequency(new FieldTerm(0, 0, 1, 0), settings);
        var body = Bm25F.WeightedFrequency(new FieldTerm(0, 0, 0, 1), settings);

        Assert.Equal(3.0, title);
        Assert.Equal(2.0, url);
        Assert.Equal(1.5, description);
        Assert.Equal(1.0, body);
        Assert.True(title > url && url > description && description > body);
    }

    [Fact]
    public void Idf_is_higher_for_a_rare_term()
    {
        Assert.True(Bm25F.Idf(100, 1) > Bm25F.Idf(100, 50));
        Assert.True(Bm25F.Idf(100, 50) > 0);
    }

    [Fact]
    public async Task Title_match_ranks_above_body_match()
    {
        using var temp = new TempDatabase();
        var store = await SearchFixture.SeedAsync(
            temp,
            ("https://a.test/one", "Coffee", "generic notes about water and heat"),
            ("https://b.test/two", "Tea", "coffee coffee poured slowly into a cup"));

        var response = await new SearchService(store).SearchAsync("coffee");

        Assert.Equal(2, response.Total);
        Assert.Equal("https://a.test/one", response.Results[0].Url);
        Assert.True(response.Results[0].Score > response.Results[1].Score);
    }

    [Fact]
    public async Task Two_word_query_needs_both_words()
    {
        using var temp = new TempDatabase();
        var store = await SearchFixture.SeedAsync(
            temp,
            ("https://a.test/both", "Notes", "alpha beta together in one sentence"),
            ("https://b.test/only", "Notes", "alpha alone without the second word"));

        var response = await new SearchService(store).SearchAsync("alpha beta");

        Assert.False(response.Partial);
        Assert.Equal(1, response.Total);
        Assert.Equal("https://a.test/both", response.Results[0].Url);
    }

    [Fact]
    public async Task Missing_word_falls_back_to_partial_results()
    {
        using var temp = new TempDatabase();
        var store = await SearchFixture.SeedAsync(
            temp,
            ("https://a.test/alpha", "Notes", "alpha appears here many times over"));

        var response = await new SearchService(store).SearchAsync("alpha gamma");

        Assert.True(response.Partial);
        Assert.Equal(1, response.Total);
    }

    [Fact]
    public async Task Typo_is_corrected_from_the_dictionary()
    {
        using var temp = new TempDatabase();
        var store = await SearchFixture.SeedAsync(
            temp,
            ("https://a.test/coffee", "Coffee", "coffee brewing needs hot water and ground beans"));

        var response = await new SearchService(store).SearchAsync("cofee");

        Assert.Equal("cofee → coffee", response.Corrected);
        Assert.Equal(1, response.Total);
        Assert.Equal("https://a.test/coffee", response.Results[0].Url);
    }

    [Fact]
    public void Short_words_are_not_corrected()
    {
        Assert.Equal(0, TypoCorrector.MaxDistanceFor("ab"));
        Assert.Equal(1, TypoCorrector.MaxDistanceFor("cofee"));
        Assert.Equal(2, TypoCorrector.MaxDistanceFor("browsing"));
    }

    [Fact]
    public async Task Unknown_query_returns_nothing()
    {
        using var temp = new TempDatabase();
        var store = await SearchFixture.SeedAsync(
            temp,
            ("https://a.test/tea", "Tea", "tea leaves steep in hot water for a few minutes"));

        var response = await new SearchService(store).SearchAsync("coffee");

        Assert.Equal(0, response.Total);
        Assert.Empty(response.Results);
        Assert.Null(response.Corrected);
    }

    [Fact]
    public async Task Pagination_splits_ranked_results()
    {
        using var temp = new TempDatabase();
        var store = await SearchFixture.SeedAsync(
            temp,
            ("https://a.test/first", "Notebook one",
                "notebook page one covers paper quality and binding details"),
            ("https://b.test/second", "Notebook two",
                "notebook page two describes covers, pockets and elastic bands"),
            ("https://c.test/third", "Notebook three",
                "notebook page three explains sizing paper weight and ruling styles"));

        var service = new SearchService(store);
        var first = await service.SearchAsync("notebook", page: 1, perPage: 2);
        var second = await service.SearchAsync("notebook", page: 2, perPage: 2);
        var third = await service.SearchAsync("notebook", page: 3, perPage: 2);

        Assert.Equal(3, first.Total);
        Assert.Equal(2, first.Results.Count);
        Assert.Single(second.Results);
        Assert.Empty(third.Results);
        Assert.Equal(2, second.Page);
    }

    [Fact]
    public async Task Snippet_contains_the_query_word()
    {
        using var temp = new TempDatabase();
        var store = await SearchFixture.SeedAsync(
            temp,
            ("https://a.test/roast", "Roasting",
                "preheat the oven then place green coffee beans on a tray and watch them change colour slowly"));

        var response = await new SearchService(store).SearchAsync("coffee");

        var snippet = response.Results[0].Snippet;
        Assert.Contains("coffee", snippet, StringComparison.Ordinal);
        Assert.True(snippet.Length <= 260, $"snippet is too long: {snippet.Length}");
    }

    [Fact]
    public async Task Language_filter_keeps_only_matching_documents()
    {
        using var temp = new TempDatabase();
        var store = await SearchFixture.SeedAsync(
            temp,
            ("https://en.test/python", "Python docs",
                "python is a programming language with a large standard library and readable syntax"),
            ("https://ru.test/python", "Питон",
                "python это язык программирования с большой стандартной библиотекой и понятным синтаксисом"));

        var service = new SearchService(store);
        var english = await service.SearchAsync("python", language: "en");
        var russian = await service.SearchAsync("python", language: "ru");

        Assert.Equal(1, english.Total);
        Assert.Equal("en", english.Results[0].Language);
        Assert.Equal(1, russian.Total);
        Assert.Equal("ru", russian.Results[0].Language);
    }

    [Fact]
    public async Task Empty_query_returns_empty_response()
    {
        using var temp = new TempDatabase();
        var store = await SearchFixture.SeedAsync(
            temp,
            ("https://a.test/x", "Something", "text about coffee and tea"));

        var response = await new SearchService(store).SearchAsync("   ");

        Assert.Equal(0, response.Total);
        Assert.Empty(response.Results);
    }

    [Fact]
    public async Task Empty_index_returns_empty_response()
    {
        using var temp = new TempDatabase();
        var store = await temp.InitAsync();

        var response = await new SearchService(store).SearchAsync("coffee");

        Assert.Equal(0, response.Total);
        Assert.Empty(response.Results);
    }

    [Fact]
    public async Task Long_query_is_limited_but_does_not_fail()
    {
        using var temp = new TempDatabase();
        var store = await SearchFixture.SeedAsync(
            temp,
            ("https://a.test/x", "Something", "text about coffee and tea"));

        var query = string.Join(' ', Enumerable.Repeat("coffee", 200));
        var response = await new SearchService(store).SearchAsync(query);

        Assert.Equal(1, response.Total);
        Assert.Single(response.Results);
    }
}
