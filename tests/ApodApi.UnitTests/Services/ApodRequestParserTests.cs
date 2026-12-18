using ApodApi.Errors;
using ApodApi.Services;

namespace ApodApi.UnitTests.Services;

public class ApodRequestParserTests
{
    [Fact]
    public void ParseDate_ValidIsoDate_ReturnsDateOnly()
    {
        var date = ApodRequestParser.ParseDate("2024-01-01");

        Assert.Equal(new DateOnly(2024, 1, 1), date);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ParseDate_NullOrWhitespace_ReturnsNull(string? value)
    {
        var date = ApodRequestParser.ParseDate(value);

        Assert.Null(date);
    }

    [Fact]
    public void ParseDate_LeapDay_ReturnsDateOnly()
    {
        var date = ApodRequestParser.ParseDate("2024-02-29");

        Assert.Equal(new DateOnly(2024, 2, 29), date);
    }

    [Theory]
    [InlineData("2026-13-01")]
    [InlineData("2023-02-29")]
    [InlineData("17/12/2026")]
    [InlineData("2026-1-5")]
    [InlineData("not-a-date")]
    public void ParseDate_InvalidFormat_ThrowsApodRequestException(string value)
    {
        Assert.Throws<ApodRequestException>(() => ApodRequestParser.ParseDate(value));
    }
}
