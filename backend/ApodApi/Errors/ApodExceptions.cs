using System.Net;

namespace ApodApi.Errors;

/// <summary>The caller sent an invalid request (maps to 400).</summary>
public sealed class ApodRequestException(string message) : Exception(message);

/// <summary>The requested page or date has no APOD (maps to 404).</summary>
public sealed class ApodNotFoundException(string message) : Exception(message);

/// <summary>NASA's API failed, was unreachable or returned something unexpected (maps to 502).</summary>
public sealed class NasaApiException(string message, HttpStatusCode? statusCode = null, Exception? innerException = null)
    : Exception(message, innerException)
{
    /// <summary>NASA's HTTP status, or null when no response was received.</summary>
    public HttpStatusCode? StatusCode { get; } = statusCode;
}
