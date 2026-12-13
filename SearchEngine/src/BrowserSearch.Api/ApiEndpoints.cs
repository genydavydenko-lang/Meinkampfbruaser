using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BrowserSearch.Core;
using BrowserSearch.Search;
using BrowserSearch.Storage;

namespace BrowserSearch.Api;

public static class ApiEndpoints
{
    public const int DefaultPerPage = 10;
    public const int MaxPerPage = 50;
    public const int MaxQueryLength = 512;

    public static WebApplication MapBrowserSearchApi(
        this WebApplication app,
        SqliteStore store,
        SearchService search,
        ApiOptions options)
    {
        app.Use(AdminTokenGuard(options));

        app.MapGet("/", async (CancellationToken cancellationToken) =>
        {
            var stats = await store.GetIndexStatisticsAsync(cancellationToken);
            var terms = await store.CountTermsAsync(cancellationToken);
            return Results.Content(
                SearchPage.Landing(stats, terms, options.DatabasePath),
                "text/html; charset=utf-8");
        });

        app.MapGet("/api/search", async (HttpContext context, CancellationToken cancellationToken) =>
        {
            if (!TryReadParameters(context.Request.Query, out var request, out var error))
                return Results.Json(new { error }, statusCode: StatusCodes.Status400BadRequest);

            var response = await search.SearchAsync(
                request.Query,
                request.Page,
                request.PerPage,
                request.Language,
                cancellationToken);

            return Results.Json(response);
        });

        var webFallback = new WebFallbackSearch();

        app.MapGet("/search", async (HttpContext context, CancellationToken cancellationToken) =>
        {
            var stats = await store.GetIndexStatisticsAsync(cancellationToken);

            if (!TryReadParameters(context.Request.Query, out var request, out var error))
            {
                var empty = SearchResponse.Empty(request.Query, request.Page, request.PerPage);
                return Results.Content(
                    SearchPage.Results(empty, stats.DocumentCount, error),
                    "text/html; charset=utf-8",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var response = await search.SearchAsync(
                request.Query,
                request.Page,
                request.PerPage,
                request.Language,
                cancellationToken);

            IReadOnlyList<WebSearchHit> webResults = Array.Empty<WebSearchHit>();
            var fallbackFailed = false;
            if (response.Results.Count == 0)
            {
                try
                {
                    webResults = await webFallback.SearchAsync(request.Query, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch
                {
                    fallbackFailed = true;
                }
            }

            return Results.Content(
                SearchPage.Results(response, stats.DocumentCount, webResults, fallbackFailed),
                "text/html; charset=utf-8");
        });

        app.MapGet("/api/stats", async (CancellationToken cancellationToken) =>
        {
            var stats = await store.GetIndexStatisticsAsync(cancellationToken);
            var hosts = await store.GetHostDocumentCountsAsync(cancellationToken);
            var lastIndexed = await store.GetLastIndexedAtAsync(cancellationToken);

            var queue = new Dictionary<string, int>
            {
                ["pending"] = await store.CountQueueAsync("pending", cancellationToken),
                ["running"] = await store.CountQueueAsync("running", cancellationToken),
                ["done"] = await store.CountQueueAsync("done", cancellationToken),
                ["failed"] = await store.CountQueueAsync("failed", cancellationToken),
                ["skipped"] = await store.CountQueueAsync("skipped", cancellationToken)
            };

            return Results.Json(new
            {
                documents = stats.DocumentCount,
                terms = await store.CountTermsAsync(cancellationToken),
                average_body_length = Math.Round(stats.AverageBodyLength, 1),
                queue,
                hosts = hosts.Select(host => new { host = host.Host, documents = host.Documents }),
                last_indexed_at = lastIndexed,
                database = options.DatabasePath
            });
        });

        app.MapGet("/api/admin/sites", async (CancellationToken cancellationToken) =>
        {
            var sites = await store.ListSitesAsync(cancellationToken);
            return Results.Json(sites.Select(site => new
            {
                host = site.Host,
                enabled = site.Enabled,
                max_depth = site.MaxDepth,
                max_pages = site.MaxPages,
                crawl_delay_ms = site.CrawlDelayMs
            }));
        });

        app.MapPost("/api/admin/sites", async (SiteRequest? request, CancellationToken cancellationToken) =>
        {
            if (request is null || string.IsNullOrWhiteSpace(request.Host))
                return Results.Json(new { error = "host is required" }, statusCode: StatusCodes.Status400BadRequest);

            var host = request.Host.Trim().ToLowerInvariant();
            if (host.Contains("://", StringComparison.Ordinal) || host.Contains('/') || host.Contains(' ') ||
                !Uri.TryCreate("https://" + host, UriKind.Absolute, out var parsed) ||
                !string.Equals(parsed.Host, host, StringComparison.OrdinalIgnoreCase))
            {
                return Results.Json(
                    new { error = "host must be a bare host name, for example docs.python.org" },
                    statusCode: StatusCodes.Status400BadRequest);
            }

            var site = new SiteRecord(
                host,
                request.Enabled ?? true,
                Math.Clamp(request.MaxDepth ?? 2, 0, 5),
                Math.Clamp(request.MaxPages ?? 200, 1, 5000),
                Math.Clamp(request.CrawlDelayMs ?? 1000, 250, 60000));

            await store.AddSiteAsync(site, cancellationToken);

            return Results.Json(new
            {
                host = site.Host,
                enabled = site.Enabled,
                max_depth = site.MaxDepth,
                max_pages = site.MaxPages,
                crawl_delay_ms = site.CrawlDelayMs
            });
        });

        app.MapDelete("/api/admin/sites/{host}", async (string host, HttpContext context, CancellationToken cancellationToken) =>
        {
            var deleteDocuments =
                bool.TryParse(context.Request.Query["delete_documents"].ToString(), out var parsed) && parsed;

            var removed = await store.RemoveSiteAsync(host, deleteDocuments, cancellationToken);
            return removed
                ? Results.Json(new { host = host.Trim().ToLowerInvariant(), deleted = true, documents_deleted = deleteDocuments })
                : Results.Json(new { error = "site not found" }, statusCode: StatusCodes.Status404NotFound);
        });

        app.MapGet("/api/admin/queue", async (HttpContext context, CancellationToken cancellationToken) =>
        {
            var state = context.Request.Query["state"].ToString();
            state = string.IsNullOrWhiteSpace(state) ? null : state.Trim().ToLowerInvariant();

            var limit = 50;
            if (int.TryParse(context.Request.Query["limit"].ToString(), out var parsedLimit))
                limit = Math.Clamp(parsedLimit, 1, 500);

            var items = await store.GetQueueAsync(state, limit, cancellationToken);
            return Results.Json(items.Select(item => new
            {
                id = item.Id,
                url = item.Url,
                host = item.Host,
                depth = item.Depth,
                state = item.State,
                attempts = item.Attempts,
                last_error = item.LastError
            }));
        });

        return app;
    }

    /// <summary>Admin endpoints need X-Admin-Token. Without a configured token they are closed.</summary>
    private static Func<HttpContext, Func<Task>, Task> AdminTokenGuard(ApiOptions options) =>
        async (context, next) =>
        {
            if (!context.Request.Path.StartsWithSegments("/api/admin", StringComparison.OrdinalIgnoreCase))
            {
                await next();
                return;
            }

            var configured = options.ConfiguredAdminToken;
            if (configured is null)
            {
                await WriteErrorAsync(context, StatusCodes.Status401Unauthorized, "admin token is not configured");
                return;
            }

            var provided = context.Request.Headers["X-Admin-Token"].ToString();
            if (!TokenEquals(provided, configured))
            {
                await WriteErrorAsync(context, StatusCodes.Status401Unauthorized, "admin token is missing or wrong");
                return;
            }

            await next();
        };

    private static bool TokenEquals(string provided, string configured) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(provided),
            Encoding.UTF8.GetBytes(configured));

    private static async Task WriteErrorAsync(HttpContext context, int status, string message)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = message }));
    }

    private readonly record struct SearchRequest(string Query, int Page, int PerPage, string? Language);

    private static bool TryReadParameters(
        IQueryCollection query,
        out SearchRequest request,
        out string? error)
    {
        var text = (query["q"].ToString() ?? string.Empty).Trim();
        var page = 1;
        var perPage = DefaultPerPage;
        string? language = null;
        request = new SearchRequest(text, page, perPage, language);
        error = null;

        if (text.Length == 0)
        {
            error = "query parameter q is required";
            return false;
        }

        if (text.Length > MaxQueryLength)
        {
            error = $"query is longer than {MaxQueryLength} characters";
            return false;
        }

        var rawPage = query["page"].ToString();
        if (!string.IsNullOrWhiteSpace(rawPage))
        {
            if (!int.TryParse(rawPage, out page))
            {
                error = "page must be a number";
                return false;
            }

            page = Math.Max(1, page);
        }

        var rawPerPage = query["per_page"].ToString();
        if (!string.IsNullOrWhiteSpace(rawPerPage))
        {
            if (!int.TryParse(rawPerPage, out perPage))
            {
                error = "per_page must be a number";
                return false;
            }

            perPage = Math.Clamp(perPage, 1, MaxPerPage);
        }

        var rawLanguage = query["lang"].ToString();
        if (!string.IsNullOrWhiteSpace(rawLanguage))
        {
            language = rawLanguage.Trim().ToLowerInvariant();
            if (language is not ("ru" or "en" or "unknown"))
            {
                error = "lang must be ru, en or unknown";
                return false;
            }
        }

        request = new SearchRequest(text, page, perPage, language);
        return true;
    }
}
