using System.Globalization;
using System.Text.Json;
using ApodApi.Errors;
using ApodApi.Logging;
using ApodApi.Models;
using Microsoft.Extensions.Options;

namespace ApodApi.Services;

public interface INasaApodClient
{
    /// <summary>All entries between start and end (inclusive), in the feed's order (newest first).</summary>
    Task<IReadOnlyList<NasaApodItem>> GetRangeAsync(DateOnly start, DateOnly end, CancellationToken cancellationToken);

    /// <summary>The entry for one day; throws NasaApiException with 404 when that day has none.</summary>
    Task<NasaApodItem> GetByDateAsync(DateOnly date, CancellationToken cancellationToken);
}

public sealed class NasaOptions
{
    public const string DefaultBaseUrl = "https://science.nasa.gov/wp-json/wp/v2/apod-basic/";

    public string BaseUrl { get; set; } = DefaultBaseUrl;

    public string ApiKey { get; set; } = "DEMO_KEY";
}

/// <summary>
/// Typed HttpClient for the science.nasa.gov APOD Basic JSON feed:
/// <list type="bullet">
/// <item><c>?date_from=YYMMDD&amp;date_to=YYMMDD&amp;per_page=25&amp;page=N</c> for a range (per_page is capped at 25)</item>
/// <item><c>/{YYMMDD}</c> for a single day</item>
/// </list>
/// </summary>
public sealed class NasaApodClient(HttpClient http, IOptions<NasaOptions> options, ILogger<NasaApodClient> logger)
    : INasaApodClient
{
    public const string HttpClientName = "NasaApod";

    /// <summary>The feed's maximum page size.</summary>
    public const int MaxPerPage = 25;

    private const string TotalHeader = "X-WP-Total";

    public async Task<IReadOnlyList<NasaApodItem>> GetRangeAsync(DateOnly start, DateOnly end, CancellationToken cancellationToken)
    {
        if (end < start)
        {
            throw new ArgumentException($"End date {end:yyyy-MM-dd} is before start date {start:yyyy-MM-dd}.", nameof(end));
        }

        var rangeQuery = $"date_from={ApodDateCode.Format(start)}&date_to={ApodDateCode.Format(end)}&per_page={MaxPerPage}";

        var (firstPage, response) = await SendAsync<List<NasaApodItem>>(BuildUrl(string.Empty, $"{rangeQuery}&page=1"), cancellationToken);
        var total = ReadTotal(response) ?? firstPage.Count;
        var pageCount = (int)Math.Ceiling(total / (double)MaxPerPage);

        if (pageCount <= 1)
        {
            return firstPage;
        }

        // Remaining pages in parallel (a 30-day month needs exactly one more)
        var remaining = await Task.WhenAll(Enumerable.Range(2, pageCount - 1).Select(page =>
            SendAsync<List<NasaApodItem>>(BuildUrl(string.Empty, $"{rangeQuery}&page={page}"), cancellationToken)));

        return [.. firstPage, .. remaining.SelectMany(r => r.Body)];
    }

    public async Task<NasaApodItem> GetByDateAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var (item, _) = await SendAsync<NasaApodItem>(BuildUrl(ApodDateCode.Format(date), string.Empty), cancellationToken);
        return item;
    }

    private string BuildUrl(string path, string query)
    {
        var apiKey = "api_key=" + Uri.EscapeDataString(options.Value.ApiKey);
        return $"{path}?{apiKey}{(query.Length > 0 ? "&" + query : string.Empty)}";
    }

    private static int? ReadTotal(ResponseInfo response) =>
        response.Total is { } text && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var total)
            ? total
            : null;

    private sealed record ResponseInfo(string? Total);

    private async Task<(T Body, ResponseInfo Info)> SendAsync<T>(string relativeUrl, CancellationToken cancellationToken)
        where T : class
    {
        var safeUrl = LogRedaction.RedactApiKey(relativeUrl);
        HttpResponseMessage response;

        try
        {
            response = await http.GetAsync(relativeUrl, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "NASA APOD API could not be reached ({Url})", safeUrl);
            throw new NasaApiException("NASA APOD API could not be reached.", innerException: ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "NASA APOD API timed out ({Url})", safeUrl);
            throw new NasaApiException("NASA APOD API timed out.", innerException: ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                logger.LogError("NASA APOD API returned {StatusCode} for {Url}: {Body}",
                    (int)response.StatusCode, safeUrl, Truncate(LogRedaction.RedactApiKey(body), 300));
                throw new NasaApiException(
                    $"NASA APOD API returned {(int)response.StatusCode} ({response.StatusCode}).", response.StatusCode);
            }

            try
            {
                var result = await response.Content.ReadFromJsonAsync<T>(cancellationToken)
                    ?? throw new NasaApiException("NASA APOD API returned an empty response.");
                var total = response.Headers.TryGetValues(TotalHeader, out var values) ? values.FirstOrDefault() : null;
                return (result, new ResponseInfo(total));
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "NASA APOD API returned an unexpected payload for {Url}", safeUrl);
                throw new NasaApiException("NASA APOD API returned an unexpected payload.", innerException: ex);
            }
        }
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength] + "…";
}
