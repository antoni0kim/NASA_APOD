using ApodApi.Models;
using ApodApi.Services;

namespace ApodApi.Endpoints;

public sealed record InstanceInfo(string Name);

public static class ApodEndpoints
{
    public static IEndpointRouteBuilder MapApodEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        // GET /api/apod?date=YYYY-MM-DD  (date optional, defaults to today)
        api.MapGet("/apod", async (string? date, IApodService apod, CancellationToken ct) =>
                TypedResults.Ok(await apod.GetByDateAsync(ApodRequestParser.ParseDate(date), ct)))
            .Produces<ApodEntry>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status502BadGateway);

        // GET /api/apod/page/1  (one month per page, newest first)
        api.MapGet("/apod/page/{page:int}", async (int page, IApodService apod, CancellationToken ct) =>
                TypedResults.Ok(await apod.GetPageAsync(page, ct)))
            .Produces<ApodPage>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status502BadGateway);

        api.MapGet("/health", (InstanceInfo instance) =>
            TypedResults.Ok(new { status = "healthy", instance = instance.Name }));

        return app;
    }
}
