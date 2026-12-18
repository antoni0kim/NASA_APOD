namespace ApodApi.Models;

/// <summary>One Astronomy Picture of the Day, cleaned up for the frontend (plain text, direct media URLs).</summary>
public sealed record ApodEntry
{
    public DateOnly Date { get; init; }

    public string Title { get; init; } = string.Empty;

    /// <summary>Plain-text explanation; paragraphs separated by blank lines.</summary>
    public string Explanation { get; init; } = string.Empty;

    /// <summary>Plain-text credit, or null when none is given.</summary>
    public string? Credit { get; init; }

    /// <summary>"image", "video" or "iframe".</summary>
    public string MediaType { get; init; } = "image";

    /// <summary>Full-size image (for videos: a still frame usable as a thumbnail).</summary>
    public string? ImageUrl { get; init; }

    /// <summary>Playable source for video/iframe entries (.mp4 or embed URL).</summary>
    public string? VideoUrl { get; init; }

    public string? AltText { get; init; }

    /// <summary>The APOD article on science.nasa.gov.</summary>
    public string? Permalink { get; init; }
}
