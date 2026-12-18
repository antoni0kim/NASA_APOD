using System.Text.Json;

namespace ApodApi.AcceptanceTests;

/// <summary>Builds API payloads for tests that intercept /api calls to simulate failures and edge cases.</summary>
internal static class FakeApi
{
    public static string Page(int page, int totalPages, params object[] items) =>
        JsonSerializer.Serialize(new
        {
            page,
            totalPages,
            startDate = "2026-11-18",
            endDate = "2026-12-17",
            items,
        });

    /// <summary>An entry in this API's own (cleaned-up) shape.</summary>
    public static object EntryObject(
        string date,
        string mediaType = "image",
        string? credit = "Test Astronomer",
        string? videoUrl = null) => new Dictionary<string, object?>
        {
            ["date"] = date,
            ["title"] = $"Fake APOD {date}",
            ["explanation"] = $"Fake explanation for {date}. " + string.Concat(Enumerable.Repeat("The universe is big. ", 40)),
            ["credit"] = credit,
            ["mediaType"] = mediaType,
            ["imageUrl"] = TransparentPixel,
            ["videoUrl"] = videoUrl,
            ["altText"] = $"Alt text for {date}",
            ["permalink"] = $"https://science.nasa.gov/image-article/apod-{date}/",
        };

    public static string Problem(int status, string title, string detail) =>
        JsonSerializer.Serialize(new { status, title, detail });

    // A 1x1 PNG so mocked cards never hit the network for images
    public const string TransparentPixel =
        "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";
}
