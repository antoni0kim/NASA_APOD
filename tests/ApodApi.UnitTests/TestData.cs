using ApodApi.Models;

namespace ApodApi.UnitTests;

internal static class TestData
{
    /// <summary>A raw item shaped like the science.nasa.gov APOD Basic feed (HTML in text fields).</summary>
    public static NasaApodItem Item(DateOnly date, string? credit = "<a href=\"https://example.test\">Jane Doe</a>", string mediaType = "image") => new()
    {
        Date = date,
        Title = $"Title {date:yyyy-MM-dd}",
        Permalink = $"https://science.nasa.gov/image-article/apod-{date:yyyy-MM-dd}/",
        Url = $"https://science.nasa.gov/image-article/apod-{date:yyyy-MM-dd}/",
        MediaType = mediaType,
        Explanation = $"<strong>Explanation:</strong> Explanation for <a href=\"https://x.test\">{date:yyyy-MM-dd}</a>.",
        Credit = credit,
        Copyright = credit,
        HdUrl = $"https://assets.science.nasa.gov/apod/{date:yyyyMMdd}.jpg",
    };
}
