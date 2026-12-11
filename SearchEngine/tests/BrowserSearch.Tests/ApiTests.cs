using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BrowserSearch.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace BrowserSearch.Tests;

public sealed class ApiTests : IAsyncLifetime
{
    private const string Token = "test-token";

    private readonly TempDatabase _temp = new();
    private WebApplicationFactory<Program>? _factory;
    private HttpClient? _client;
    private string? _previousDb;
    private string? _previousToken;
    private string? _previousUrl;

    public async Task InitializeAsync()
    {
        _previousDb = Environment.GetEnvironmentVariable("BROWSERSEARCH_DB");
        _previousToken = Environment.GetEnvironmentVariable("BROWSERSEARCH_ADMIN_TOKEN");
        _previousUrl = Environment.GetEnvironmentVariable("BROWSERSEARCH_URL");

        await SearchFixture.SeedAsync(
            _temp,
            ("https://site.test/coffee", "Coffee brewing",
                "coffee beans are ground then hot water is poured slowly over them for flavour"),
            ("https://site.test/tea", "Tea brewing",
                "tea leaves steep in hot water, and the drink is served without milk"),
            ("https://ru.test/kofe", "Кофе",
                "кофе это напиток из обжаренных зёрен, который готовят горячей водой и подают в чашке"));

        Environment.SetEnvironmentVariable("BROWSERSEARCH_DB", _temp.Path);
        Environment.SetEnvironmentVariable("BROWSERSEARCH_ADMIN_TOKEN", Token);
        Environment.SetEnvironmentVariable("BROWSERSEARCH_URL", "http://127.0.0.1:5180");

        _factory = new WebApplicationFactory<Program>();
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_factory is not null)
            await _factory.DisposeAsync();

        Environment.SetEnvironmentVariable("BROWSERSEARCH_DB", _previousDb);
        Environment.SetEnvironmentVariable("BROWSERSEARCH_ADMIN_TOKEN", _previousToken);
        Environment.SetEnvironmentVariable("BROWSERSEARCH_URL", _previousUrl);
        _temp.Dispose();
    }

    [Fact]
    public async Task Search_endpoint_returns_ranked_json()
    {
        var response = await Client.GetAsync("/api/search?q=coffee");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("coffee", json.GetProperty("query").GetString());
        Assert.Equal(1, json.GetProperty("page").GetInt32());
        Assert.Equal(10, json.GetProperty("per_page").GetInt32());
        Assert.True(json.GetProperty("total").GetInt64() >= 1);

        var results = json.GetProperty("results");
        Assert.True(results.GetArrayLength() >= 1);
        Assert.Contains("coffee", results[0].GetProperty("url").GetString(), StringComparison.OrdinalIgnoreCase);
        Assert.True(results[0].GetProperty("score").GetDouble() > 0);
        Assert.False(string.IsNullOrWhiteSpace(results[0].GetProperty("snippet").GetString()));
    }

    [Fact]
    public async Task Search_endpoint_corrects_a_typo()
    {
        var response = await Client.GetAsync("/api/search?q=cofee");
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("cofee → coffee", json.GetProperty("corrected").GetString());
        Assert.True(json.GetProperty("total").GetInt64() >= 1);
    }

    [Fact]
    public async Task Missing_query_returns_400_json()
    {
        var response = await Client.GetAsync("/api/search");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("q", json.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Too_long_query_returns_400_json()
    {
        var response = await Client.GetAsync("/api/search?q=" + new string('a', 600));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Bad_language_returns_400_json()
    {
        var response = await Client.GetAsync("/api/search?q=coffee&lang=de");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Page_and_per_page_are_clamped()
    {
        var response = await Client.GetAsync("/api/search?q=coffee&page=0&per_page=1000");
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, json.GetProperty("page").GetInt32());
        Assert.Equal(50, json.GetProperty("per_page").GetInt32());
    }

    [Fact]
    public async Task Stats_endpoint_reports_the_index()
    {
        var response = await Client.GetAsync("/api/stats");
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, json.GetProperty("documents").GetInt64());
        Assert.True(json.GetProperty("terms").GetInt64() > 0);
        Assert.Equal(_temp.Path, json.GetProperty("database").GetString());

        var hosts = json.GetProperty("hosts").EnumerateArray()
            .Select(host => host.GetProperty("host").GetString())
            .ToList();
        Assert.Contains("site.test", hosts);
    }

    [Fact]
    public async Task Html_results_page_renders_hits()
    {
        var response = await Client.GetAsync("/search?q=coffee");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("text/html", response.Content.Headers.ContentType?.MediaType ?? string.Empty);
        Assert.Contains("Coffee brewing", html);
        Assert.Contains("https://site.test/coffee", html);
        Assert.Contains("action=\"/search\"", html);
    }

    [Fact]
    public async Task Html_results_page_shows_an_error_for_an_empty_query()
    {
        var response = await Client.GetAsync("/search");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Запрос", html);
        Assert.Contains("q is required", html);
    }

    [Fact]
    public async Task Landing_page_reports_index_size()
    {
        var response = await Client.GetAsync("/");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Документов в индексе: 3", html);
    }

    [Fact]
    public async Task Admin_endpoints_need_the_token()
    {
        var withoutToken = await Client.GetAsync("/api/admin/sites");
        Assert.Equal(HttpStatusCode.Unauthorized, withoutToken.StatusCode);

        var wrongToken = await Client.GetAsync("/api/admin/sites");
        Assert.Equal(HttpStatusCode.Unauthorized, wrongToken.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/sites");
        request.Headers.Add("X-Admin-Token", Token);
        var withToken = await Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, withToken.StatusCode);
    }

    [Fact]
    public async Task Admin_can_add_and_remove_a_site()
    {
        using var create = new HttpRequestMessage(HttpMethod.Post, "/api/admin/sites")
        {
            Content = JsonContent.Create(new { host = "Docs.Example.Test", max_depth = 1, max_pages = 10, crawl_delay_ms = 1500 })
        };
        create.Headers.Add("X-Admin-Token", Token);

        var created = await Client.SendAsync(create);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        var json = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("docs.example.test", json.GetProperty("host").GetString());
        Assert.Equal(1, json.GetProperty("max_depth").GetInt32());

        using var remove = new HttpRequestMessage(HttpMethod.Delete, "/api/admin/sites/docs.example.test");
        remove.Headers.Add("X-Admin-Token", Token);
        var removed = await Client.SendAsync(remove);
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);

        using var removeAgain = new HttpRequestMessage(HttpMethod.Delete, "/api/admin/sites/docs.example.test");
        removeAgain.Headers.Add("X-Admin-Token", Token);
        var again = await Client.SendAsync(removeAgain);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
    }

    [Fact]
    public async Task Admin_rejects_a_bad_host_value()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/admin/sites")
        {
            Content = new StringContent("{\"host\":\"https://example.test/path\"}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add("X-Admin-Token", Token);

        var response = await Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Admin_api_is_closed_when_no_token_is_configured()
    {
        Environment.SetEnvironmentVariable("BROWSERSEARCH_ADMIN_TOKEN", null);

        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/admin/sites");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("not configured", json.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Unknown_path_returns_404()
    {
        var response = await Client.GetAsync("/api/missing");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private HttpClient Client => _client ?? throw new InvalidOperationException("test client is not ready");
}
