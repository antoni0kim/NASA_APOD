using Serilog;

namespace ApodApi.Logging;

/// <summary>Adds "who" (client IP and user agent) and the redacted query to each request log entry.</summary>
public static class RequestLogEnricher
{
    public const string Unknown = "unknown";

    public static void Enrich(IDiagnosticContext diagnosticContext, HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(diagnosticContext);
        ArgumentNullException.ThrowIfNull(httpContext);

        // RemoteIpAddress already holds the real client IP: UseForwardedHeaders reads X-Forwarded-For from NGINX
        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString();
        var userAgent = httpContext.Request.Headers.UserAgent.ToString();

        diagnosticContext.Set("ClientIp", string.IsNullOrWhiteSpace(clientIp) ? Unknown : clientIp);
        diagnosticContext.Set("UserAgent", string.IsNullOrWhiteSpace(userAgent) ? Unknown : userAgent);
        diagnosticContext.Set("QueryString", LogRedaction.RedactApiKey(httpContext.Request.QueryString.Value));
    }
}
