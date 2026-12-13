using BrowserSearch.Index;

namespace BrowserSearch.Search;

/// <summary>Query text to index tokens. Owner limit: 512 characters, 16 tokens.</summary>
public static class QueryParser
{
    public const int MaxQueryLength = 512;
    public const int MaxQueryTokens = 16;

    public static string Normalize(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return string.Empty;

        var text = query.Trim();
        text = TextNormalizer.Collapse(TextNormalizer.Normalize(text));
        return text.Length > MaxQueryLength ? text[..MaxQueryLength] : text;
    }

    public static IReadOnlyList<string> Tokenize(string? query)
    {
        var text = Normalize(query);
        if (text.Length == 0)
            return Array.Empty<string>();

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>();

        foreach (var token in Index.Tokenizer.Tokenize(text))
        {
            if (!seen.Add(token))
                continue;

            result.Add(token);
            if (result.Count >= MaxQueryTokens)
                break;
        }

        return result;
    }
}
