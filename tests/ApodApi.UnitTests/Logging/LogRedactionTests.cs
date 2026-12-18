using ApodApi.Logging;

namespace ApodApi.UnitTests.Logging;

public class LogRedactionTests
{
    [Fact]
    public void RedactApiKey_QueryContainsKey_ReplacesValueWithStars()
    {
        var result = LogRedaction.RedactApiKey("?api_key=SECRET123");

        Assert.Equal("?api_key=***", result);
    }

    [Fact]
    public void RedactApiKey_KeyInMiddleOfQuery_KeepsOtherParameters()
    {
        var result = LogRedaction.RedactApiKey("?date=2024-01-01&api_key=SECRET123&thumbs=true");

        Assert.Equal("?date=2024-01-01&api_key=***&thumbs=true", result);
    }

    [Fact]
    public void RedactApiKey_UppercaseParameterName_StillRedacts()
    {
        var result = LogRedaction.RedactApiKey("https://x.test/?API_KEY=SECRET123");

        Assert.DoesNotContain("SECRET123", result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void RedactApiKey_NullOrEmpty_ReturnsEmptyString(string? value)
    {
        var result = LogRedaction.RedactApiKey(value);

        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void RedactApiKey_NoKeyPresent_ReturnsInputUnchanged()
    {
        const string query = "?date=2024-01-01";

        var result = LogRedaction.RedactApiKey(query);

        Assert.Equal(query, result);
    }
}
