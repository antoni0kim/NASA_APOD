using ApodApi.Services;
using Microsoft.Extensions.Time.Testing;

namespace ApodApi.UnitTests.Services;

public class ApodClockTests
{
    [Fact]
    public void GetToday_MiddayUtc_ReturnsSameCalendarDate()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 17, 17, 0, 0, TimeSpan.Zero));

        var today = ApodClock.GetToday(time);

        Assert.Equal(new DateOnly(2026, 12, 17), today);
    }

    [Fact]
    public void GetToday_ShortlyAfterUtcMidnightInWinter_ReturnsPreviousEasternDate()
    {
        // 03:00 UTC = 22:00 EST the previous day: NASA has not published the new APOD yet
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 17, 3, 0, 0, TimeSpan.Zero));

        var today = ApodClock.GetToday(time);

        Assert.Equal(new DateOnly(2026, 12, 16), today);
    }

    [Fact]
    public void GetToday_SummerTime_UsesEasternDaylightOffset()
    {
        // 04:30 UTC = 00:30 EDT (UTC-4) on July 1st; with a fixed UTC-5 it would still be June 30th
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 7, 1, 4, 30, 0, TimeSpan.Zero));

        var today = ApodClock.GetToday(time);

        Assert.Equal(new DateOnly(2026, 7, 1), today);
    }

    [Fact]
    public void GetToday_NullTimeProvider_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ApodClock.GetToday(null!));
    }
}
