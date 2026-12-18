using System.Net;
using ApodApi.Errors;
using ApodApi.Models;
using ApodApi.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Time.Testing;
using Moq;

namespace ApodApi.UnitTests.Services;

public sealed class ApodServiceTests : IDisposable
{
    // 17:00 UTC = 12:00 EST, so "today" for APOD is 2026-12-17
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 17, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 17);

    private readonly Mock<INasaApodClient> _nasa = new(MockBehavior.Strict);
    private readonly FakeTimeProvider _time = new(Now);
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());

    private ApodService CreateSut() => new(_nasa.Object, _cache, _time);

    public void Dispose() => _cache.Dispose();

    private void SetupRange(DateOnly start, DateOnly end, params NasaApodItem[] items) =>
        _nasa.Setup(n => n.GetRangeAsync(start, end, It.IsAny<CancellationToken>()))
            .ReturnsAsync(items);

    // ---------- GetPageAsync ----------

    [Fact]
    public async Task GetPageAsync_PageOne_RequestsLast30DaysFromNasa()
    {
        var start = Today.AddDays(-29);
        SetupRange(start, Today, TestData.Item(Today));

        await CreateSut().GetPageAsync(1, CancellationToken.None);

        _nasa.Verify(n => n.GetRangeAsync(start, Today, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetPageAsync_ValidPage_ReturnsPagingMetadata()
    {
        SetupRange(Today.AddDays(-59), Today.AddDays(-30), TestData.Item(Today.AddDays(-30)));

        var page = await CreateSut().GetPageAsync(2, CancellationToken.None);

        Assert.Equal(2, page.Page);
        Assert.Equal(ApodPaging.GetTotalPages(Today), page.TotalPages);
        Assert.Equal(Today.AddDays(-59), page.StartDate);
        Assert.Equal(Today.AddDays(-30), page.EndDate);
    }

    [Fact]
    public async Task GetPageAsync_RawItems_ReturnsMappedPlainTextEntries()
    {
        SetupRange(Today.AddDays(-29), Today, TestData.Item(Today));

        var page = await CreateSut().GetPageAsync(1, CancellationToken.None);

        var entry = Assert.Single(page.Items);
        Assert.Equal("Jane Doe", entry.Credit);
        Assert.Equal($"Explanation for {Today:yyyy-MM-dd}.", entry.Explanation);
        Assert.Equal($"https://assets.science.nasa.gov/apod/{Today:yyyyMMdd}.jpg", entry.ImageUrl);
    }

    [Fact]
    public async Task GetPageAsync_UnorderedEntries_ReturnsNewestFirst()
    {
        SetupRange(Today.AddDays(-29), Today,
            TestData.Item(Today.AddDays(-2)), TestData.Item(Today), TestData.Item(Today.AddDays(-1)));

        var page = await CreateSut().GetPageAsync(1, CancellationToken.None);

        Assert.Equal([Today, Today.AddDays(-1), Today.AddDays(-2)], page.Items.Select(i => i.Date));
    }

    [Fact]
    public async Task GetPageAsync_SamePageTwice_CallsNasaOnlyOnce()
    {
        SetupRange(Today.AddDays(-29), Today, TestData.Item(Today));
        var sut = CreateSut();

        await sut.GetPageAsync(1, CancellationToken.None);
        await sut.GetPageAsync(1, CancellationToken.None);

        _nasa.Verify(n => n.GetRangeAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetPageAsync_TodayNotPublishedYet_ReturnsAvailableDays()
    {
        // The feed simply omits unpublished days instead of failing
        SetupRange(Today.AddDays(-29), Today, TestData.Item(Today.AddDays(-1)), TestData.Item(Today.AddDays(-2)));

        var page = await CreateSut().GetPageAsync(1, CancellationToken.None);

        Assert.Equal(Today.AddDays(-1), page.Items[0].Date);
        Assert.Equal(2, page.Items.Count);
    }

    [Fact]
    public async Task GetPageAsync_FeedReturnsDuplicatesOrOutOfRangeDays_FiltersThemOut()
    {
        var start = Today.AddDays(-29);
        SetupRange(start, Today,
            TestData.Item(Today), TestData.Item(Today), TestData.Item(start.AddDays(-1)), TestData.Item(Today.AddDays(1)));

        var page = await CreateSut().GetPageAsync(1, CancellationToken.None);

        Assert.Equal(Today, Assert.Single(page.Items).Date);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task GetPageAsync_PageLessThanOne_ThrowsApodRequestExceptionWithoutCallingNasa(int page)
    {
        await Assert.ThrowsAsync<ApodRequestException>(() => CreateSut().GetPageAsync(page, CancellationToken.None));

        _nasa.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetPageAsync_PageBeyondLast_ThrowsApodNotFoundException()
    {
        var beyondLast = ApodPaging.GetTotalPages(Today) + 1;

        await Assert.ThrowsAsync<ApodNotFoundException>(() => CreateSut().GetPageAsync(beyondLast, CancellationToken.None));
    }

    [Fact]
    public async Task GetPageAsync_NasaFails_PropagatesNasaApiExceptionAndDoesNotCache()
    {
        _nasa.SetupSequence(n => n.GetRangeAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NasaApiException("NASA down", HttpStatusCode.ServiceUnavailable))
            .ReturnsAsync([TestData.Item(Today)]);
        var sut = CreateSut();

        await Assert.ThrowsAsync<NasaApiException>(() => sut.GetPageAsync(1, CancellationToken.None));
        var retried = await sut.GetPageAsync(1, CancellationToken.None);

        Assert.Single(retried.Items);
    }

    // ---------- GetByDateAsync ----------

    [Fact]
    public async Task GetByDateAsync_ValidDate_ReturnsMappedEntry()
    {
        var date = new DateOnly(2024, 1, 1);
        _nasa.Setup(n => n.GetByDateAsync(date, It.IsAny<CancellationToken>())).ReturnsAsync(TestData.Item(date));

        var entry = await CreateSut().GetByDateAsync(date, CancellationToken.None);

        Assert.Equal(date, entry.Date);
        Assert.Equal("Jane Doe", entry.Credit);
    }

    [Fact]
    public async Task GetByDateAsync_NoDate_UsesTodayInEasternTime()
    {
        // 02:00 UTC on the 18th is still the 17th in New York
        _time.SetUtcNow(new DateTimeOffset(2026, 12, 18, 2, 0, 0, TimeSpan.Zero));
        _nasa.Setup(n => n.GetByDateAsync(Today, It.IsAny<CancellationToken>())).ReturnsAsync(TestData.Item(Today));

        var entry = await CreateSut().GetByDateAsync(null, CancellationToken.None);

        Assert.Equal(Today, entry.Date);
    }

    [Fact]
    public async Task GetByDateAsync_CachedDate_DoesNotCallNasaAgain()
    {
        var date = new DateOnly(2024, 1, 1);
        _nasa.Setup(n => n.GetByDateAsync(date, It.IsAny<CancellationToken>())).ReturnsAsync(TestData.Item(date));
        var sut = CreateSut();

        await sut.GetByDateAsync(date, CancellationToken.None);
        await sut.GetByDateAsync(date, CancellationToken.None);

        _nasa.Verify(n => n.GetByDateAsync(date, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetByDateAsync_FirstApodDate_IsAccepted()
    {
        var first = ApodPaging.FirstApodDate;
        _nasa.Setup(n => n.GetByDateAsync(first, It.IsAny<CancellationToken>())).ReturnsAsync(TestData.Item(first));

        var entry = await CreateSut().GetByDateAsync(first, CancellationToken.None);

        Assert.Equal(first, entry.Date);
    }

    [Fact]
    public async Task GetByDateAsync_DateBeforeFirstApod_ThrowsApodRequestException()
    {
        await Assert.ThrowsAsync<ApodRequestException>(() =>
            CreateSut().GetByDateAsync(ApodPaging.FirstApodDate.AddDays(-1), CancellationToken.None));

        _nasa.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetByDateAsync_FutureDate_ThrowsApodRequestException()
    {
        await Assert.ThrowsAsync<ApodRequestException>(() =>
            CreateSut().GetByDateAsync(Today.AddDays(1), CancellationToken.None));

        _nasa.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetByDateAsync_NasaReturns404_ThrowsApodNotFoundException()
    {
        var date = new DateOnly(2024, 1, 1);
        _nasa.Setup(n => n.GetByDateAsync(date, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NasaApiException("No data", HttpStatusCode.NotFound));

        await Assert.ThrowsAsync<ApodNotFoundException>(() => CreateSut().GetByDateAsync(date, CancellationToken.None));
    }

    [Fact]
    public async Task GetByDateAsync_NasaUnavailable_ThrowsNasaApiException()
    {
        var date = new DateOnly(2024, 1, 1);
        _nasa.Setup(n => n.GetByDateAsync(date, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NasaApiException("NASA down", HttpStatusCode.ServiceUnavailable));

        await Assert.ThrowsAsync<NasaApiException>(() => CreateSut().GetByDateAsync(date, CancellationToken.None));
    }
}
