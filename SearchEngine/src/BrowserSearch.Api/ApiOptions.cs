namespace BrowserSearch.Api;

public sealed record ApiOptions
{
    public required string BaseUrl { get; init; }
    public required string DatabasePath { get; init; }
    public string? AdminToken { get; init; }

    /// <summary>True only when an admin token is set. Without it the admin API answers 401.</summary>
    public string? ConfiguredAdminToken =>
        string.IsNullOrWhiteSpace(AdminToken) ? null : AdminToken;

    /// <summary>The backend must never listen on a public address.</summary>
    public static bool IsLoopbackUrl(string? url, out string? error)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            error = "url must be an absolute http URL, for example http://127.0.0.1:5180";
            return false;
        }

        if (!uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            error = "url scheme must be http";
            return false;
        }

        if (!uri.IsLoopback)
        {
            error = "url host must be a loopback address: 127.0.0.1 or localhost";
            return false;
        }

        error = null;
        return true;
    }
}

/// <summary>Body of POST /api/admin/sites.</summary>
public sealed record SiteRequest(
    string? Host,
    bool? Enabled,
    int? MaxDepth,
    int? MaxPages,
    int? CrawlDelayMs);
