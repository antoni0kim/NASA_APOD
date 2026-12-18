using System.Net;
using ApodApi.Errors;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Moq;

namespace ApodApi.UnitTests.Errors;

public class ApodExceptionHandlerTests
{
    private readonly Mock<IProblemDetailsService> _problemDetails = new();
    private readonly Mock<ILogger<ApodExceptionHandler>> _logger = new();
    private ProblemDetailsContext? _written;

    public ApodExceptionHandlerTests()
    {
        _logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        _problemDetails.Setup(p => p.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Callback<ProblemDetailsContext>(ctx => _written = ctx)
            .Returns(ValueTask.FromResult(true));
    }

    private ApodExceptionHandler CreateSut() => new(_problemDetails.Object, _logger.Object);

    private void VerifyLogged(LogLevel level) =>
        _logger.Verify(l => l.Log(
            level,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception?>(),
            (Func<It.IsAnyType, Exception?, string>)It.IsAny<object>()), Times.Once);

    // ---------- Map ----------

    public static TheoryData<Exception, int> MappedExceptions => new()
    {
        { new ApodRequestException("bad"), StatusCodes.Status400BadRequest },
        { new ApodNotFoundException("missing"), StatusCodes.Status404NotFound },
        { new NasaApiException("down", HttpStatusCode.ServiceUnavailable), StatusCodes.Status502BadGateway },
        { new InvalidOperationException("bug"), StatusCodes.Status500InternalServerError },
    };

    [Theory]
    [MemberData(nameof(MappedExceptions))]
    public void Map_KnownAndUnknownExceptions_ReturnsExpectedStatus(Exception exception, int expectedStatus)
    {
        var (status, _) = ApodExceptionHandler.Map(exception);

        Assert.Equal(expectedStatus, status);
    }

    // ---------- TryHandleAsync ----------

    [Fact]
    public async Task TryHandleAsync_NasaApiException_Writes502ProblemDetailsAndLogsError()
    {
        var context = new DefaultHttpContext();

        var handled = await CreateSut().TryHandleAsync(context, new NasaApiException("NASA down"), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status502BadGateway, context.Response.StatusCode);
        Assert.Equal(StatusCodes.Status502BadGateway, _written!.ProblemDetails.Status);
        VerifyLogged(LogLevel.Error);
    }

    [Fact]
    public async Task TryHandleAsync_ApodRequestException_Writes400WithMessageAndLogsWarning()
    {
        var context = new DefaultHttpContext();

        await CreateSut().TryHandleAsync(context, new ApodRequestException("Page must be 1 or greater."), CancellationToken.None);

        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        Assert.Equal("Page must be 1 or greater.", _written!.ProblemDetails.Detail);
        VerifyLogged(LogLevel.Warning);
    }

    [Fact]
    public async Task TryHandleAsync_UnknownException_Writes500WithoutLeakingMessage()
    {
        var context = new DefaultHttpContext();

        await CreateSut().TryHandleAsync(context, new InvalidOperationException("connection string=secret"), CancellationToken.None);

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.DoesNotContain("secret", _written!.ProblemDetails.Detail ?? string.Empty);
    }

    [Fact]
    public async Task TryHandleAsync_ProblemDetailsServiceCannotWrite_ReturnsFalse()
    {
        _problemDetails.Setup(p => p.TryWriteAsync(It.IsAny<ProblemDetailsContext>())).Returns(ValueTask.FromResult(false));

        var handled = await CreateSut().TryHandleAsync(new DefaultHttpContext(), new NasaApiException("down"), CancellationToken.None);

        Assert.False(handled);
    }
}
