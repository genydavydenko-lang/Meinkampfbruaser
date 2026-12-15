using System.Text;

namespace BrowserSearch.Index;

public static class TextNormalizer
{
    /// <summary>NFKC, lower case, ё to е, single spaces.</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var normalized = text.Normalize(NormalizationForm.FormKC).ToLowerInvariant().Replace('ё', 'е');

        var builder = new StringBuilder(normalized.Length);
        var lastWasSpace = true;

        foreach (var c in normalized)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                if (!lastWasSpace)
                {
                    builder.Append(' ');
                    lastWasSpace = true;
                }
                continue;
            }

            builder.Append(c);
            lastWasSpace = false;
        }

        return builder.ToString().Trim();
    }

    public static string Collapse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var builder = new StringBuilder(text.Length);
        var lastWasSpace = true;

        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c))
            {
                if (!lastWasSpace)
                {
                    builder.Append(' ');
                    lastWasSpace = true;
                }
                continue;
            }

            builder.Append(c);
            lastWasSpace = false;
        }

        return builder.ToString().Trim();
    }

    /// <summary>URL words for the url field: host plus path segments.</summary>
    public static string UrlText(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return string.Empty;

        var path = uri.AbsolutePath.Replace('/', ' ').Replace('-', ' ').Replace('_', ' ').Replace('.', ' ');
        return Normalize(uri.Host + " " + path);
    }
}
