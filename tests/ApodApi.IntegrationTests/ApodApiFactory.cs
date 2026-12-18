using System.Net;
using System.Text;
using System.Text.Json;
using System.Web;
using ApodApi.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Moq.Protected;

namespace ApodApi.IntegrationTests;

/// <summary>
/// Boots the real API (DI, Serilog, caching, exception handling, typed HttpClient).
/// Only NASA's HTTP endpoint is replaced by a Moq HttpMessageHandler.
/// </summary>
public sealed class ApodApiFactory : WebApplicationFactory<Program>
{
    public const string ApiKey = "integration-secret-key";
    public const string InstanceName = "itest-backend";

    public string LogDirectory { get; } = Path.Combine(Path.GetTempPath(), "apod-itest-logs", Guid.NewGuid().ToString("N"));

    public Mock<HttpMessageHandler> NasaHandler { get; } = new();

    public List<Uri> NasaRequests { get; } = [];

    public ApodApiFactory()
    {
        NasaHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync((HttpRequestMessage request, CancellationToken _) =>
            {
                lock (NasaRequests)
                {
                    NasaRequests.Add(request.RequestUri!);
                }
                return FakeNasaResponse(request.RequestUri!);
            });
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("NASA_API_KEY", ApiKey);
        builder.UseSetting("INSTANCE_NAME", InstanceName);
        builder.UseSetting("LOG_DIRECTORY", LogDirectory);

        builder.ConfigureTestServices(services =>
            services.AddHttpClient(NasaApodClient.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => NasaHandler.Object));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try
        {
            Directory.Delete(LogDirectory, recursive: true);
        }
        catch (IOException)
        {
            // Best effort cleanup of temp logs
        }
    }

    /// <summary>
    /// Mimics the science.nasa.gov APOD Basic feed: /{YYMMDD} for one day, otherwise
    /// date_from/date_to (YYMMDD) with page/per_page (max 25), newest first, and an X-WP-Total header.
    /// </summary>
    private static HttpResponseMessage FakeNasaResponse(Uri uri)
    {
        var query = HttpUtility.ParseQueryString(uri.Query);
        var lastSegment = uri.AbsolutePath.TrimEnd('/').Split('/')[^1];

        if (lastSegment != "apod-basic")
        {
            return Json(Item(ParseCode(lastSegment)));
        }

        var from = ParseCode(query["date_from"]!);
        var to = ParseCode(query["date_to"]!);
        var perPage = Math.Min(int.Parse(query["per_page"] ?? "25"), 25);
        var page = int.Parse(query["page"] ?? "1");

        var all = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(i => to.AddDays(-i)).ToList();
        var response = Json(all.Skip((page - 1) * perPage).Take(perPage).Select(Item).ToList());
        response.Headers.Add("X-WP-Total", all.Count.ToString());
        return response;
    }

    private static DateOnly ParseCode(string yymmdd) =>
        DateOnly.ParseExact(yymmdd, "yyMMdd", System.Globalization.CultureInfo.InvariantCulture);

    private static HttpResponseMessage Json(object body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
    };

    private static Dictionary<string, object> Item(DateOnly date) => new()
    {
        ["date"] = date.ToString("yyyy-MM-dd"),
        ["post_id"] = date.DayNumber,
        ["title"] = $"Fake APOD {date:yyyy-MM-dd}",
        ["permalink"] = $"https://science.nasa.gov/image-article/apod-{date:yyyy-MM-dd}/",
        ["media_type"] = "image",
        ["explanation"] = "<strong>Explanation:</strong> A fake <a href=\"https://x.test\">picture</a> of the cosmos.",
        ["credit"] = "<a href=\"https://x.test\">Test Astronomer</a>",
        ["copyright"] = "<a href=\"https://x.test\">Test Astronomer</a>",
        ["alt"] = "A fake picture",
        ["url"] = $"https://science.nasa.gov/image-article/apod-{date:yyyy-MM-dd}/",
        ["hdurl"] = $"https://assets.science.nasa.gov/apod/{date:yyyyMMdd}.jpg",
        ["basic_html"] = "<!doctype html><html></html>",
    };
}
