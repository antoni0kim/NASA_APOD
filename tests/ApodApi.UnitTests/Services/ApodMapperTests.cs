using ApodApi.Models;
using ApodApi.Services;

namespace ApodApi.UnitTests.Services;

public class ApodMapperTests
{
    private static readonly DateOnly Date = new(2026, 12, 17);

    [Fact]
    public void Map_ImageItem_UsesHdUrlAsImageAndPermalinkAsArticle()
    {
        var item = TestData.Item(Date);

        var entry = ApodMapper.Map(item);

        Assert.Equal(Date, entry.Date);
        Assert.Equal("image", entry.MediaType);
        Assert.Equal(item.HdUrl, entry.ImageUrl);
        Assert.Equal(item.Permalink, entry.Permalink);
        Assert.Null(entry.VideoUrl);
    }

    [Fact]
    public void Map_HtmlExplanation_ReturnsPlainTextWithoutLabelOrTomorrowTeaser()
    {
        var item = TestData.Item(Date) with
        {
            Explanation = "<strong>Explanation:</strong> Do you <a href=\"https://x.test\">make a wish</a>?" +
                          "<br><br><strong>Tomorrow's picture:</strong> what's next?",
        };

        var entry = ApodMapper.Map(item);

        Assert.Equal("Do you make a wish?", entry.Explanation);
    }

    [Fact]
    public void Map_HtmlCredit_ReturnsPlainTextCredit()
    {
        var item = TestData.Item(Date, credit: "<a href=\"https://x.test\">Alessandro Ravagnin</a> (<a href=\"https://y.test\">UAI</a>)");

        var entry = ApodMapper.Map(item);

        Assert.Equal("Alessandro Ravagnin (UAI)", entry.Credit);
    }

    [Fact]
    public void Map_CreditWithLabel_StripsCreditPrefix()
    {
        var item = TestData.Item(Date, credit: "Credit: NASA/JPL-Caltech SPHEREx");

        var entry = ApodMapper.Map(item);

        Assert.Equal("NASA/JPL-Caltech SPHEREx", entry.Credit);
    }

    [Fact]
    public void Map_CreditMissingButCopyrightPresent_FallsBackToCopyright()
    {
        var item = TestData.Item(Date, credit: null) with { Copyright = "Jane Doe" };

        var entry = ApodMapper.Map(item);

        Assert.Equal("Jane Doe", entry.Credit);
    }

    [Fact]
    public void Map_NoCreditAtAll_ReturnsNullCredit()
    {
        var item = TestData.Item(Date, credit: null);

        var entry = ApodMapper.Map(item);

        Assert.Null(entry.Credit);
    }

    [Fact]
    public void Map_VideoItem_ExtractsMp4FromBasicHtmlAndKeepsStillFrameAsImage()
    {
        var item = TestData.Item(Date, mediaType: "video") with
        {
            HdUrl = "https://assets.science.nasa.gov/apod/frame.jpg",
            BasicHtml = "<html><body><video controls title=\"\">\n<source src=\"https://assets.science.nasa.gov/apod/clip.mp4\" type=\"video/mp4\"></video></body></html>",
        };

        var entry = ApodMapper.Map(item);

        Assert.Equal("video", entry.MediaType);
        Assert.Equal("https://assets.science.nasa.gov/apod/clip.mp4", entry.VideoUrl);
        Assert.Equal("https://assets.science.nasa.gov/apod/frame.jpg", entry.ImageUrl);
    }

    [Fact]
    public void Map_IframeItem_ExtractsEmbedUrlAndDecodesEntities()
    {
        var item = TestData.Item(Date, mediaType: "iframe") with
        {
            BasicHtml = "<iframe width=\"960\" src=\"https://www.youtube.com/embed/abc?rel=0&amp;autoplay=0\"></iframe>",
        };

        var entry = ApodMapper.Map(item);

        Assert.Equal("iframe", entry.MediaType);
        Assert.Equal("https://www.youtube.com/embed/abc?rel=0&autoplay=0", entry.VideoUrl);
    }

    [Fact]
    public void Map_VideoWithoutBasicHtml_ReturnsNullVideoUrl()
    {
        var item = TestData.Item(Date, mediaType: "video") with { BasicHtml = null };

        var entry = ApodMapper.Map(item);

        Assert.Null(entry.VideoUrl);
    }

    [Fact]
    public void Map_MissingOptionalFields_UsesSafeDefaults()
    {
        var item = new NasaApodItem { Date = Date, Url = "https://science.nasa.gov/a/", HdUrl = " " };

        var entry = ApodMapper.Map(item);

        Assert.Equal("image", entry.MediaType);
        Assert.Equal(string.Empty, entry.Title);
        Assert.Equal(string.Empty, entry.Explanation);
        Assert.Null(entry.ImageUrl);
        Assert.Null(entry.AltText);
        Assert.Equal("https://science.nasa.gov/a/", entry.Permalink);
    }

    [Fact]
    public void Map_AltWithEncodedApostrophe_DecodesAltText()
    {
        var item = TestData.Item(Date) with { Alt = "The Sun&#039;s equator" };

        var entry = ApodMapper.Map(item);

        Assert.Equal("The Sun's equator", entry.AltText);
    }

    [Fact]
    public void Map_NullItem_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ApodMapper.Map(null!));
    }
}
