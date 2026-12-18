using System.Net;
using System.Text.RegularExpressions;

namespace ApodApi.Services;

/// <summary>Converts the HTML fragments in the NASA feed to safe plain text.</summary>
public static partial class HtmlText
{
    /// <summary>Strips tags and decodes entities. &lt;br&gt; and &lt;p&gt; become line breaks unless singleLine is set.</summary>
    public static string ToPlainText(string? html, bool singleLine = false)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var text = LineBreakTags().Replace(html, "\n");
        text = Tags().Replace(text, string.Empty);
        text = WebUtility.HtmlDecode(text).Replace('\u00a0', ' ');

        if (singleLine)
        {
            return AnyWhitespace().Replace(text, " ").Trim();
        }

        text = HorizontalWhitespace().Replace(text, " ");
        text = SpaceAroundNewline().Replace(text, "\n");
        text = ExtraNewlines().Replace(text, "\n\n");
        return text.Trim();
    }

    [GeneratedRegex(@"<\s*(br|/p|/div)\s*/?\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreakTags();

    [GeneratedRegex(@"<[^>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\s+")]
    private static partial Regex AnyWhitespace();

    [GeneratedRegex(@"[^\S\n]+")]
    private static partial Regex HorizontalWhitespace();

    [GeneratedRegex(@" ?\n ?")]
    private static partial Regex SpaceAroundNewline();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex ExtraNewlines();
}
