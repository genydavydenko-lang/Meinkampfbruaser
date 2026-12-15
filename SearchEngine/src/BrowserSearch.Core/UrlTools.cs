namespace BrowserSearch.Core;

public static class UrlTools
{
    /// <summary>Canonical form used for the queue and the documents table.</summary>
    public static string? Canonicalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri))
            return null;

        if (!IsHttp(uri))
            return null;

        var builder = new UriBuilder(uri)
        {
            Fragment = string.Empty,
            Host = uri.Host.ToLowerInvariant(),
            Scheme = uri.Scheme.ToLowerInvariant()
        };

        if ((builder.Scheme == "http" && builder.Port == 80) ||
            (builder.Scheme == "https" && builder.Port == 443))
            builder.Port = -1;

        return builder.Uri.AbsoluteUri;
    }

    public static bool IsHttp(Uri uri) =>
        uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
        uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);

    public static string HostOf(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host.ToLowerInvariant() : string.Empty;

    /// <summary>True when a URL looks private: login, logout, account pages.</summary>
    public static bool LooksPrivate(string url)
    {
        var lower = url.ToLowerInvariant();
        return lower.Contains("login") || lower.Contains("signin") || lower.Contains("sign-in") ||
               lower.Contains("logout") || lower.Contains("/password") || lower.Contains("session=") ||
               lower.Contains("captcha");
    }

    public static bool SameHost(string a, string b) =>
        string.Equals(HostOf(a), HostOf(b), StringComparison.OrdinalIgnoreCase);

    public static string PathAndQuery(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.PathAndQuery : "/";
}
