using BrowserSearch.Core;

namespace BrowserSearch.Search;

/// <summary>Owner-approved ranking values: title 3.0, URL 2.0, description 1.5, body 1.0.</summary>
public sealed record Bm25Settings
{
    public double TitleWeight { get; init; } = 3.0;
    public double UrlWeight { get; init; } = 2.0;
    public double DescriptionWeight { get; init; } = 1.5;
    public double BodyWeight { get; init; } = 1.0;
    public double K1 { get; init; } = 1.2;
    public double B { get; init; } = 0.75;

    public double PhraseTitleBonus { get; init; } = 2.0;
    public double AllWordsTitleBonus { get; init; } = 1.0;
    public double LanguageBonus { get; init; } = 0.3;
    public double FreshnessBonus { get; init; } = 0.5;
    public TimeSpan FreshnessWindow { get; init; } = TimeSpan.FromDays(30);

    public int MaxPerPage { get; init; } = 50;
    public int MaxRankedDocuments { get; init; } = 1000;
}

/// <summary>BM25F with weighted field frequencies and one document-length normalization.</summary>
public static class Bm25F
{
    /// <summary>nft(t,d) = w_title*tf_title + w_url*tf_url + w_desc*tf_desc + w_body*tf_body.</summary>
    public static double WeightedFrequency(FieldTerm termFrequency, Bm25Settings settings) =>
        settings.TitleWeight * termFrequency.Title +
        settings.UrlWeight * termFrequency.Url +
        settings.DescriptionWeight * termFrequency.Description +
        settings.BodyWeight * termFrequency.Body;

    public static double Idf(long documentCount, long documentFrequency)
    {
        if (documentCount <= 0)
            return 0;

        var df = Math.Clamp(documentFrequency, 0, documentCount);
        return Math.Log(1 + (documentCount - df + 0.5) / (df + 0.5));
    }

    public static double Score(
        double idf,
        double weightedFrequency,
        double documentLength,
        double averageLength,
        Bm25Settings settings)
    {
        if (idf <= 0 || weightedFrequency <= 0)
            return 0;

        var average = averageLength > 0 ? averageLength : 1;
        var length = Math.Max(1, documentLength);
        var denominator = weightedFrequency + settings.K1 * (1 - settings.B + settings.B * length / average);
        return idf * weightedFrequency * (settings.K1 + 1) / denominator;
    }
}
