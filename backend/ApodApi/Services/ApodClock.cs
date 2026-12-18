namespace ApodApi.Services;

/// <summary>NASA publishes APOD on US Eastern time, so "today" is the current date in New York.</summary>
public static class ApodClock
{
    private static readonly TimeZoneInfo Eastern = ResolveEastern();

    public static DateOnly GetToday(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        var easternNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), Eastern);
        return DateOnly.FromDateTime(easternNow.DateTime);
    }

    private static TimeZoneInfo ResolveEastern()
    {
        try
        {
            // IANA id works on Linux and on Windows (.NET 6+ with ICU)
            return TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return TimeZoneInfo.CreateCustomTimeZone("EST", TimeSpan.FromHours(-5), "EST", "EST");
        }
    }
}
