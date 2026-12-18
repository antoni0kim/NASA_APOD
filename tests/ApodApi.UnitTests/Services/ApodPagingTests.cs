using ApodApi.Errors;
using ApodApi.Services;

namespace ApodApi.UnitTests.Services;

public class ApodPagingTests
{
    private static readonly DateOnly Today = new(2026, 12, 17);

    // ---------- GetTotalPages ----------

    [Fact]
    public void GetTotalPages_TodayWellAfterFirstApod_ReturnsDaysDividedIntoPages()
    {
        // Arrange: 60 days of APODs (first day + 59) => exactly 2 pages of 30
        var today = ApodPaging.FirstApodDate.AddDays(59);

        // Act
        var totalPages = ApodPaging.GetTotalPages(today);

        // Assert
        Assert.Equal(2, totalPages);
    }

    [Fact]
    public void GetTotalPages_TodayIsFirstApodDate_ReturnsOne()
    {
        var totalPages = ApodPaging.GetTotalPages(ApodPaging.FirstApodDate);

        Assert.Equal(1, totalPages);
    }

    [Theory]
    [InlineData(29, 1)]
    [InlineData(30, 2)]
    public void GetTotalPages_SpanOnPageBoundary_RollsOverToNextPageAtDay31(int daysAfterFirst, int expectedPages)
    {
        var totalPages = ApodPaging.GetTotalPages(ApodPaging.FirstApodDate.AddDays(daysAfterFirst));

        Assert.Equal(expectedPages, totalPages);
    }

    [Fact]
    public void GetTotalPages_TodayBeforeFirstApod_ReturnsZero()
    {
        var totalPages = ApodPaging.GetTotalPages(ApodPaging.FirstApodDate.AddDays(-1));

        Assert.Equal(0, totalPages);
    }

    // ---------- GetRange ----------

    [Fact]
    public void GetRange_PageOne_ReturnsLast30DaysEndingToday()
    {
        var (start, end) = ApodPaging.GetRange(1, Today);

        Assert.Equal(Today, end);
        Assert.Equal(Today.AddDays(-29), start);
    }

    [Fact]
    public void GetRange_PageTwo_ReturnsThe30DaysBeforePageOne()
    {
        var (start, end) = ApodPaging.GetRange(2, Today);

        Assert.Equal(Today.AddDays(-30), end);
        Assert.Equal(Today.AddDays(-59), start);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void GetRange_PageLessThanOne_ThrowsApodRequestException(int page)
    {
        Assert.Throws<ApodRequestException>(() => ApodPaging.GetRange(page, Today));
    }

    [Fact]
    public void GetRange_PageBeyondTotalPages_ThrowsApodNotFoundException()
    {
        var beyondLast = ApodPaging.GetTotalPages(Today) + 1;

        Assert.Throws<ApodNotFoundException>(() => ApodPaging.GetRange(beyondLast, Today));
    }

    [Fact]
    public void GetRange_LastPage_StartIsClampedToFirstApodDate()
    {
        var lastPage = ApodPaging.GetTotalPages(Today);

        var (start, end) = ApodPaging.GetRange(lastPage, Today);

        Assert.Equal(ApodPaging.FirstApodDate, start);
        Assert.True(end >= start);
        Assert.True(end.DayNumber - start.DayNumber < ApodPaging.DaysPerPage);
    }
}
