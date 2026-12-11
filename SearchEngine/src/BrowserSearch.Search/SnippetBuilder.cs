using BrowserSearch.Index;

namespace BrowserSearch.Search;

/// <summary>Short text around the first query match. Text is never invented.</summary>
public static class SnippetBuilder
{
    public const int DefaultMaxLength = 240;

    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "the", "a", "an", "and", "or", "of", "to", "in", "on", "for", "with", "is", "are", "was", "were",
        "и", "в", "во", "на", "с", "со", "по", "для", "что", "это", "как", "не", "из", "или", "от", "до", "при"
    };

    public static IReadOnlyList<string> RemoveStopWords(IReadOnlyList<string> tokens)
    {
        if (tokens.Count <= 1)
            return tokens;

        var kept = tokens.Where(token => !StopWords.Contains(token)).ToArray();
        return kept.Length > 0 ? kept : tokens;
    }

    public static string Build(string? text, IReadOnlyList<string> terms, int maxLength = DefaultMaxLength)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        maxLength = Math.Max(40, maxLength);
        var source = TextNormalizer.Collapse(text);
        var hit = FindFirstHit(source, terms);

        if (hit < 0)
            return Cut(source, 0, maxLength);

        var start = Math.Max(0, hit - maxLength / 3);
        if (start > 0)
        {
            var space = source.IndexOf(' ', start);
            if (space > 0 && space < hit)
                start = space + 1;
        }

        var end = Math.Min(source.Length, start + maxLength);
        if (end < source.Length)
        {
            var space = source.LastIndexOf(' ', end);
            if (space > start)
                end = space;
        }

        var window = source[start..end].Trim();
        var prefix = start > 0 ? "…" : string.Empty;
        var suffix = end < source.Length ? "…" : string.Empty;
        return prefix + window + suffix;
    }

    private static string Cut(string source, int start, int maxLength)
    {
        if (source.Length <= maxLength)
            return source;

        var end = source.LastIndexOf(' ', Math.Min(source.Length, maxLength));
        if (end <= 0)
            end = maxLength;

        return source[..end].TrimEnd() + "…";
    }

    private static int FindFirstHit(string source, IReadOnlyList<string> terms)
    {
        var best = -1;
        foreach (var term in terms)
        {
            if (string.IsNullOrEmpty(term))
                continue;

            var index = source.IndexOf(term, StringComparison.Ordinal);
            if (index >= 0 && (best < 0 || index < best))
                best = index;
        }

        return best;
    }
}
