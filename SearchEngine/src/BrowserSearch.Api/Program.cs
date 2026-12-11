using System.Text.Json;
using BrowserSearch.Api;
using BrowserSearch.Search;
using BrowserSearch.Storage;
using Microsoft.AspNetCore.Http.Json;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddSimpleConsole(options => options.SingleLine = true);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
});

var dbPath = FirstValue(builder.Configuration["db"], builder.Configuration["BROWSERSEARCH_DB"])
             ?? SqliteStore.DefaultDbPath();
var baseUrl = FirstValue(builder.Configuration["url"], builder.Configuration["BROWSERSEARCH_URL"])
              ?? "http://127.0.0.1:5180";

if (!ApiOptions.IsLoopbackUrl(baseUrl, out var urlError))
{
    Console.Error.WriteLine("refusing to start: " + urlError);
    return 1;
}

builder.WebHost.UseUrls(baseUrl);

var store = new SqliteStore(dbPath);
await store.InitializeAsync();
var search = new SearchService(store);

var options = new ApiOptions
{
    BaseUrl = baseUrl,
    DatabasePath = store.DatabasePath,
    AdminToken = FirstValue(builder.Configuration["BROWSERSEARCH_ADMIN_TOKEN"])
};

var app = builder.Build();
app.MapBrowserSearchApi(store, search, options);

Console.WriteLine($"browsersearch-api listening on {baseUrl}");
Console.WriteLine($"database: {store.DatabasePath}");
Console.WriteLine(options.ConfiguredAdminToken is null
    ? "admin api: disabled (BROWSERSEARCH_ADMIN_TOKEN is not set)"
    : "admin api: enabled (X-Admin-Token required)");

await app.RunAsync();
return 0;

static string? FirstValue(params string?[] values) =>
    values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();

public partial class Program
{
}
