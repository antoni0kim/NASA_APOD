using System.Net;
using System.Text.RegularExpressions;
using ApodApi.Models;

namespace ApodApi.Services;

/// <summary>Maps the raw NASA feed item to the clean entry served by this API.</summary>
public static partial class ApodMapper
{
    public static ApodEntry Map(NasaApodItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        var mediaType = string.IsNullOrWhiteSpace(item.MediaType) ? "image" : item.MediaType.Trim().ToLowerInvariant();
        var credit = CleanCredit(item.Credit ?? item.Copyright);

        return new ApodEntry
        {
            Date = item.Date,
            Title = HtmlText.ToPlainText(item.Title, singleLine: true),
            Explanation = CleanExplanation(item.Explanation),
            Credit = credit.Length == 0 ? null : credit,
            MediaType = mediaType,
            ImageUrl = NullIfBlank(item.HdUrl),
            VideoUrl = mediaType == "image" ? null : ExtractMediaSource(item.BasicHtml),
            AltText = NullIfBlank(HtmlText.ToPlainText(item.Alt, singleLine: true)),
            Permalink = NullIfBlank(item.Permalink) ?? NullIfBlank(item.Url),
        };
    }

    /// <summary>Removes the "Explanation:" label and the trailing "Tomorrow's picture:" teaser.</summary>
    private static string CleanExplanation(string? html)
    {
        var text = HtmlText.ToPlainText(html);
        text = ExplanationLabel().Replace(text, string.Empty);
        text = TomorrowTeaser().Replace(text, string.Empty);
        return text.Trim();
    }

    private static string CleanCredit(string? html) =>
        CreditLabel().Replace(HtmlText.ToPlainText(html, singleLine: true), string.Empty).Trim();

    /// <summary>Finds the first &lt;source&gt;/&lt;video&gt;/&lt;iframe&gt; src in the APOD Basic HTML.</summary>
    private static string? ExtractMediaSource(string? basicHtml)
    {
        if (string.IsNullOrWhiteSpace(basicHtml))
        {
            return null;
        }
        var match = MediaSource().Match(basicHtml);
        return match.Success ? WebUtility.HtmlDecode(match.Groups["src"].Value) : null;
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [GeneratedRegex(@"^\s*Explanation:\s*", RegexOptions.IgnoreCase)]
    private static partial Regex ExplanationLabel();

    [GeneratedRegex(@"\s*Tomorrow'?s picture:.*$", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TomorrowTeaser();

    [GeneratedRegex(@"^\s*(Image\s+)?Credit( & Copyright)?\s*:\s*", RegexOptions.IgnoreCase)]
    private static partial Regex CreditLabel();

    [GeneratedRegex(@"<(?:source|video|iframe)\b[^>]*?\bsrc\s*=\s*[""'](?<src>[^""']+)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex MediaSource();
}
