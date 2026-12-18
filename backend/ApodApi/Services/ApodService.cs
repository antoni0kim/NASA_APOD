using System.Net;
using ApodApi.Errors;
using ApodApi.Models;
using Microsoft.Extensions.Caching.Memory;

namespace ApodApi.Services;

public interface IApodService
{
    Task<ApodPage> GetPageAsync(int page, CancellationToken cancellationToken);

    Task<ApodEntry> GetByDateAsync(DateOnly? date, CancellationToken cancellationToken);
}

/// <summary>Paging, validation, mapping and caching on top of the NASA client.</summary>
public sealed class ApodService(
    INasaApodClient nasa,
    IMemoryCache cache,
    TimeProvider timeProvider) : IApodService
{
    // The newest month can still gain today's entry, so it is refreshed hourly; older months are stable
    private static readonly TimeSpan RecentCacheDuration = TimeSpan.FromHours(1);
    private static readonly TimeSpan PastCacheDuration = TimeSpan.FromHours(24);

    public async Task<ApodPage> GetPageAsync(int page, CancellationToken cancellationToken)
    {
        var today = ApodClock.GetToday(timeProvider);
        var (start, end) = ApodPaging.GetRange(page, today);
        var cacheKey = $"apod:range:{start:yyyy-MM-dd}:{end:yyyy-MM-dd}";

        if (!cache.TryGetValue(cacheKey, out IReadOnlyList<ApodEntry>? items) || items is null)
        {
            var raw = await nasa.GetRangeAsync(start, end, cancellationToken);
            items = raw
                .Where(i => i.Date >= start && i.Date <= end)
                .DistinctBy(i => i.Date)
                .Select(ApodMapper.Map)
                .OrderByDescending(e => e.Date)
                .ToList();
            cache.Set(cacheKey, items, end >= today ? RecentCacheDuration : PastCacheDuration);
        }

        return new ApodPage(page, ApodPaging.GetTotalPages(today), start, end, items);
    }

    public async Task<ApodEntry> GetByDateAsync(DateOnly? date, CancellationToken cancellationToken)
    {
        var today = ApodClock.GetToday(timeProvider);
        var day = date ?? today;

        if (day < ApodPaging.FirstApodDate || day > today)
        {
            throw new ApodRequestException(
                $"Date must be between {ApodPaging.FirstApodDate:yyyy-MM-dd} and {today:yyyy-MM-dd}.");
        }

        var cacheKey = $"apod:date:{day:yyyy-MM-dd}";
        if (cache.TryGetValue(cacheKey, out ApodEntry? cached) && cached is not null)
        {
            return cached;
        }

        ApodEntry entry;
        try
        {
            entry = ApodMapper.Map(await nasa.GetByDateAsync(day, cancellationToken));
        }
        catch (NasaApiException ex) when (ex.StatusCode is HttpStatusCode.NotFound)
        {
            throw new ApodNotFoundException($"No APOD entry exists for {day:yyyy-MM-dd}.");
        }

        cache.Set(cacheKey, entry, day >= today ? RecentCacheDuration : PastCacheDuration);
        return entry;
    }
}
