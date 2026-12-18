using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ApodApi.Errors;

/// <summary>Turns exceptions into ProblemDetails responses and logs them.</summary>
public sealed class ApodExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApodExceptionHandler> logger)
    : IExceptionHandler
{
    public static (int Status, string Title) Map(Exception exception) => exception switch
    {
        ApodRequestException => (StatusCodes.Status400BadRequest, "Invalid request"),
        ApodNotFoundException => (StatusCodes.Status404NotFound, "Not found"),
        NasaApiException => (StatusCodes.Status502BadGateway, "NASA APOD service unavailable"),
        _ => (StatusCodes.Status500InternalServerError, "Unexpected error"),
    };

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = Map(exception);
        var request = httpContext.Request;

        if (status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Request {Method} {Path} failed with {StatusCode}: {Title}",
                request.Method, request.Path, status, title);
        }
        else
        {
            logger.LogWarning("Request {Method} {Path} rejected with {StatusCode}: {Reason}",
                request.Method, request.Path, status, exception.Message);
        }

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                // Our own exception messages are safe to show; anything else stays generic
                Detail = status == StatusCodes.Status500InternalServerError
                    ? "An unexpected error occurred. Please try again later."
                    : exception.Message,
            },
        });
    }
}
