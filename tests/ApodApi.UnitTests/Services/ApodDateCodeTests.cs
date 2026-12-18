using ApodApi.Services;

namespace ApodApi.UnitTests.Services;

public class ApodDateCodeTests
{
    [Fact]
    public void Format_RecentDate_ReturnsYyMmDd()
    {
        var code = ApodDateCode.Format(new DateOnly(2014, 9, 18));

        Assert.Equal("140918", code);
    }

    [Fact]
    public void Format_FirstApodDate_ReturnsNineteenNinetiesCode()
    {
        var code = ApodDateCode.Format(ApodPaging.FirstApodDate);

        Assert.Equal("950616", code);
    }

    [Fact]
    public void Format_Year2000_KeepsLeadingZeros()
    {
        var code = ApodDateCode.Format(new DateOnly(2000, 1, 5));

        Assert.Equal("000105", code);
    }

    [Fact]
    public void Format_DateBeforeFirstApod_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ApodDateCode.Format(ApodPaging.FirstApodDate.AddDays(-1)));
    }

    [Fact]
    public void Format_DateACenturyLater_ThrowsBecauseCodeWouldBeAmbiguous()
    {
        // 2095-06-16 would produce 950616, the same code as the first APOD
        Assert.Throws<ArgumentOutOfRangeException>(() => ApodDateCode.Format(ApodPaging.FirstApodDate.AddYears(100)));
    }
}
