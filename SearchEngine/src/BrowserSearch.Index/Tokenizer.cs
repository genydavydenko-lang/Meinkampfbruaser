using System.Text;

namespace BrowserSearch.Index;

public static class Tokenizer
{
    public const int MinTokenLength = 2;
    public const int MaxTokenLength = 40;

    /// <summary>Splits normalized text into letter/digit tokens.</summary>
    public static IReadOnlyList<string> Tokenize(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return Array.Empty<string>();

        var tokens = new List<string>();
        var builder = new StringBuilder();

        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(rune))
            {
                builder.Append(rune.ToString());
                continue;
            }

            Flush(tokens, builder);
        }

        Flush(tokens, builder);
        return tokens;
    }

    private static void Flush(List<string> tokens, StringBuilder builder)
    {
        if (builder.Length == 0)
            return;

        if (builder.Length >= MinTokenLength && builder.Length <= MaxTokenLength)
            tokens.Add(builder.ToString());

        builder.Clear();
    }
}
