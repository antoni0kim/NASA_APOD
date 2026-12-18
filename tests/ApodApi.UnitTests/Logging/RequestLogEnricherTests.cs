using System.Net;
using ApodApi.Logging;
using Microsoft.AspNetCore.Http;
using Moq;
using Serilog;

namespace ApodApi.UnitTests.Logging;

public class RequestLogEnricherTests
{
    private readonly Mock<IDiagnosticContext> _diagnostics = new();

    [Fact]
    public void Enrich_RequestWithIpAndUserAgent_SetsClientIpAndUserAgent()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.7");
        context.Request.Headers.UserAgent = "Mozilla/5.0 (Test)";

        RequestLogEnricher.Enrich(_diagnostics.Object, context);

        _diagnostics.Verify(d => d.Set("ClientIp", "203.0.113.7", It.IsAny<bool>()), Times.Once);
        _diagnostics.Verify(d => d.Set("UserAgent", "Mozilla/5.0 (Test)", It.IsAny<bool>()), Times.Once);
    }

    [Fact]
    public void Enrich_QueryContainsApiKey_SetsRedactedQueryString()
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString("?date=2024-01-01&api_key=SECRET123");

        RequestLogEnricher.Enrich(_diagnostics.Object, context);

        _diagnostics.Verify(d => d.Set("QueryString", "?date=2024-01-01&api_key=***", It.IsAny<bool>()), Times.Once);
    }

    [Fact]
    public void Enrich_MissingIpAndUserAgent_SetsUnknown()
    {
        var context = new DefaultHttpContext();

        RequestLogEnricher.Enrich(_diagnostics.Object, context);

        _diagnostics.Verify(d => d.Set("ClientIp", "unknown", It.IsAny<bool>()), Times.Once);
        _diagnostics.Verify(d => d.Set("UserAgent", "unknown", It.IsAny<bool>()), Times.Once);
        _diagnostics.Verify(d => d.Set("QueryString", string.Empty, It.IsAny<bool>()), Times.Once);
    }

    [Fact]
    public void Enrich_NullHttpContext_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => RequestLogEnricher.Enrich(_diagnostics.Object, null!));
    }
}
