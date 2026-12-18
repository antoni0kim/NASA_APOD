namespace ApodApi.Models;

/// <summary>One month (30 days) of APOD entries, newest first.</summary>
public sealed record ApodPage(
    int Page,
    int TotalPages,
    DateOnly StartDate,
    DateOnly EndDate,
    IReadOnlyList<ApodEntry> Items);
