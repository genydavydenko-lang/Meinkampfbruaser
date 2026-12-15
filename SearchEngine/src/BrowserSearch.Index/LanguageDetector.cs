namespace BrowserSearch.Index;

public static class LanguageDetector
{
    /// <summary>Returns "ru", "en" or "unknown" from the letter mix.</summary>
    public static string Detect(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "unknown";

        var cyrillic = 0;
        var latin = 0;

        foreach (var c in text)
        {
            if (c is >= 'а' and <= 'я' or 'ё')
                cyrillic++;
            else if (c is >= 'a' and <= 'z')
                latin++;
        }

        var total = cyrillic + latin;
        if (total < 20)
            return "unknown";

        var cyrRatio = (double)cyrillic / total;
        if (cyrRatio >= 0.3)
            return "ru";
        if (cyrRatio <= 0.05)
            return "en";
        return "unknown";
    }
}
