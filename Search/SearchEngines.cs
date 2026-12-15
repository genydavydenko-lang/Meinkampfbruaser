namespace Browser.Search;

/// <summary>Builds the real internet search address. It never points at the local backend.</summary>
internal static class SearchEngines
{
    /// <summary>Yandex search results page for the query.</summary>
    public static Uri Yandex(string query) =>
        new("https://yandex.ru/search/?text=" + Uri.EscapeDataString(query));
}
