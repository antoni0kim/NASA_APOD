using ApodApi.Services;

namespace ApodApi.UnitTests.Services;

public class HtmlTextTests
{
    [Fact]
    public void ToPlainText_HtmlWithLinksAndEntities_ReturnsDecodedTextWithoutTags()
    {
        var text = HtmlText.ToPlainText("Do you <a href=\"https://x.test\">make a wish</a> &amp; see Torra\u00f1o&#039;s sky?");

        Assert.Equal("Do you make a wish & see Torra\u00f1o's sky?", text);
    }

    [Fact]
    public void ToPlainText_LineBreakTags_BecomeParagraphBreaks()
    {
        var text = HtmlText.ToPlainText("First part.<br><br><br><strong>Gallery:</strong> photos");

        Assert.Equal("First part.\n\nGallery: photos", text);
    }

    [Fact]
    public void ToPlainText_SingleLine_CollapsesAllWhitespace()
    {
        var text = HtmlText.ToPlainText("<a href=\"#\">Jane</a>\n  (<a href=\"#\">Club</a>)<br>License: CC", singleLine: true);

        Assert.Equal("Jane (Club) License: CC", text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ToPlainText_NullOrBlank_ReturnsEmptyString(string? html)
    {
        Assert.Equal(string.Empty, HtmlText.ToPlainText(html));
    }

    [Fact]
    public void ToPlainText_ScriptTagsInInput_AreRemovedNotExecutedAsMarkup()
    {
        var text = HtmlText.ToPlainText("Safe<script>alert(1)</script> text");

        Assert.DoesNotContain("<", text);
        Assert.StartsWith("Safe", text);
    }

    [Fact]
    public void ToPlainText_NonBreakingSpaces_AreNormalised()
    {
        var text = HtmlText.ToPlainText("Gallery:&nbsp;\u00a0Geminids");

        Assert.Equal("Gallery: Geminids", text);
    }
}
