using System.Net;
using System.Text;
using System.Web;
using ApodApi.Errors;
using ApodApi.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Moq.Protected;

namespace ApodApi.UnitTests.Services;

public class NasaApodClientTests
{
    private const string ApiKey = "test-key";

    private const string SingleItemJson = """
        {
          "date": "2024-01-01",
          "post_id": 1231324,
          "title": "NGC 1232: A Grand Design Spiral Galaxy",
          "permalink": "https://science.nasa.gov/image-article/apod-2024-january-1/",
          "media_type": "image",
          "explanation": "<strong>Explanation:</strong> A spiral galaxy.",
          "credit": "<a href=\"https://x.test\">FORS Team</a>",
          "copyright": "<a href=\"https://x.test\">FORS Team</a>",
          "alt": "A spiral galaxy",
          "url": "https://science.nasa.gov/image-article/apod-2024-january-1/",
          "hdurl": "https://assets.science.nasa.gov/apod/ngc1232.jpg",
          "basic_html": "<!doctype html><html></html>",
          "basic_html_url": "https://science.nasa.gov/wp-json/wp/v2/apod-basic/240101/html"
        }
        """;

    private readonly Mock<HttpMessageHandler> _handler = new(MockBehavior.Strict);
    private readonly List<Uri> _sent = [];

    private NasaApodClient CreateClient()
    {
        var http = new HttpClient(_handler.Object) { BaseAddress = new Uri(NasaOptions.DefaultBaseUrl) };
        return new NasaApodClient(http, Options.Create(new NasaOptions { ApiKey = ApiKey }), NullLogger<NasaApodClient>.Instance);
    }

    /// <summary>Responds per request; the function receives the request URI.</summary>
    private void Respond(Func<Uri, HttpResponseMessage> responder)
    {
        _handler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync((HttpRequestMessage request, CancellationToken _) =>
            {
                lock (_sent)
                {
                    _sent.Add(request.RequestUri!);
                }
                return responder(request.RequestUri!);
            });
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK, int? total = null)
    {
        var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        if (total is not null)
        {
            response.Headers.Add("X-WP-Total", total.Value.ToString());
        }
        return response;
    }

    private static string Items(DateOnly newest, int count) =>
        "[" + string.Join(",", Enumerable.Range(0, count).Select(i =>
            $$"""{"date":"{{newest.AddDays(-i):yyyy-MM-dd}}","title":"Day {{i}}","media_type":"image"}""")) + "]";

    private void ThrowOnSend(Exception exception) =>
        _handler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(exception);

    // ---------- GetRangeAsync ----------

    [Fact]
    public async Task GetRangeAsync_ThreeDays_SendsYyMmDdFiltersAndReturnsItems()
    {
        Respond(_ => Json(Items(new DateOnly(2026, 12, 17), 3), total: 3));

        var items = await CreateClient().GetRangeAsync(new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 17), CancellationToken.None);

        Assert.Equal(3, items.Count);
        var uri = Assert.Single(_sent);
        Assert.Equal(new Uri(NasaOptions.DefaultBaseUrl).AbsolutePath, uri.AbsolutePath);
        var query = HttpUtility.ParseQueryString(uri.Query);
        Assert.Equal("261215", query["date_from"]);
        Assert.Equal("261217", query["date_to"]);
        Assert.Equal("25", query["per_page"]);
        Assert.Equal("1", query["page"]);
        Assert.Equal(ApiKey, query["api_key"]);
    }

    [Fact]
    public async Task GetRangeAsync_MoreThan25Entries_FetchesSecondPageAndCombines()
    {
        var newest = new DateOnly(2026, 12, 17);
        Respond(uri => HttpUtility.ParseQueryString(uri.Query)["page"] == "1"
            ? Json(Items(newest, 25), total: 30)
            : Json(Items(newest.AddDays(-25), 5), total: 30));

        var items = await CreateClient().GetRangeAsync(newest.AddDays(-29), newest, CancellationToken.None);

        Assert.Equal(30, items.Count);
        Assert.Equal(2, _sent.Count);
        Assert.Contains(_sent, u => HttpUtility.ParseQueryString(u.Query)["page"] == "2");
    }

    [Fact]
    public async Task GetRangeAsync_NoEntriesInRange_ReturnsEmptyListWithSingleCall()
    {
        Respond(_ => Json("[]", total: 0));

        var items = await CreateClient().GetRangeAsync(new DateOnly(2026, 12, 17), new DateOnly(2026, 12, 17), CancellationToken.None);

        Assert.Empty(items);
        Assert.Single(_sent);
    }

    [Fact]
    public async Task GetRangeAsync_TotalHeaderMissing_UsesFirstPageOnly()
    {
        Respond(_ => Json(Items(new DateOnly(2026, 12, 17), 25)));

        var items = await CreateClient().GetRangeAsync(new DateOnly(2026, 11, 18), new DateOnly(2026, 12, 17), CancellationToken.None);

        Assert.Equal(25, items.Count);
        Assert.Single(_sent);
    }

    [Fact]
    public async Task GetRangeAsync_EndBeforeStart_ThrowsArgumentExceptionWithoutCallingNasa()
    {
        // Strict mock with no setup: any HTTP call would fail the test
        await Assert.ThrowsAsync<ArgumentException>(() =>
            CreateClient().GetRangeAsync(new DateOnly(2024, 1, 2), new DateOnly(2024, 1, 1), CancellationToken.None));
    }

    [Fact]
    public async Task GetRangeAsync_NasaReturns400_ThrowsNasaApiExceptionWithStatusCode()
    {
        Respond(_ => Json("""{"code":"rest_invalid_param"}""", HttpStatusCode.BadRequest));

        var ex = await Assert.ThrowsAsync<NasaApiException>(() =>
            CreateClient().GetRangeAsync(new DateOnly(2024, 1, 1), new DateOnly(2024, 1, 2), CancellationToken.None));

        Assert.Equal(HttpStatusCode.BadRequest, ex.StatusCode);
    }

    // ---------- GetByDateAsync ----------

    [Fact]
    public async Task GetByDateAsync_ExistingDay_RequestsYyMmDdRouteAndMapsFields()
    {
        Respond(_ => Json(SingleItemJson));

        var item = await CreateClient().GetByDateAsync(new DateOnly(2024, 1, 1), CancellationToken.None);

        Assert.EndsWith("/apod-basic/240101", Assert.Single(_sent).AbsolutePath);
        Assert.Equal(new DateOnly(2024, 1, 1), item.Date);
        Assert.Equal("image", item.MediaType);
        Assert.Equal("https://assets.science.nasa.gov/apod/ngc1232.jpg", item.HdUrl);
        Assert.Equal(1231324, item.PostId);
    }

    [Fact]
    public async Task GetByDateAsync_NasaReturns404_ThrowsNasaApiExceptionWithoutLeakingKey()
    {
        Respond(_ => Json("""{"code":"not_found"}""", HttpStatusCode.NotFound));

        var ex = await Assert.ThrowsAsync<NasaApiException>(() =>
            CreateClient().GetByDateAsync(new DateOnly(2024, 1, 1), CancellationToken.None));

        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        Assert.DoesNotContain(ApiKey, ex.Message);
    }

    [Fact]
    public async Task GetByDateAsync_NetworkFailure_ThrowsNasaApiException()
    {
        ThrowOnSend(new HttpRequestException("Connection refused"));

        var ex = await Assert.ThrowsAsync<NasaApiException>(() =>
            CreateClient().GetByDateAsync(new DateOnly(2024, 1, 1), CancellationToken.None));

        Assert.Null(ex.StatusCode);
        Assert.IsType<HttpRequestException>(ex.InnerException);
    }

    [Fact]
    public async Task GetByDateAsync_Timeout_ThrowsNasaApiException()
    {
        ThrowOnSend(new TaskCanceledException("The request timed out."));

        await Assert.ThrowsAsync<NasaApiException>(() =>
            CreateClient().GetByDateAsync(new DateOnly(2024, 1, 1), CancellationToken.None));
    }

    [Theory]
    [InlineData("<html>Service Unavailable</html>")]
    [InlineData("null")]
    public async Task GetByDateAsync_MalformedOrEmptyJson_ThrowsNasaApiException(string body)
    {
        Respond(_ => Json(body));

        await Assert.ThrowsAsync<NasaApiException>(() =>
            CreateClient().GetByDateAsync(new DateOnly(2024, 1, 1), CancellationToken.None));
    }

    [Fact]
    public async Task GetByDateAsync_DateBeforeFirstApod_ThrowsWithoutCallingNasa()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            CreateClient().GetByDateAsync(new DateOnly(1990, 1, 1), CancellationToken.None));
    }

    [Fact]
    public async Task GetByDateAsync_CallerCancels_ThrowsOperationCanceledException()
    {
        Respond(_ => Json(SingleItemJson));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateClient().GetByDateAsync(new DateOnly(2024, 1, 1), cts.Token));
    }
}
