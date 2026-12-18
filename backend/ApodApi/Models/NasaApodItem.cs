using System.Text.Json.Serialization;

namespace ApodApi.Models;

/// <summary>
/// Raw item from the science.nasa.gov "APOD Basic" JSON feed (/wp-json/wp/v2/apod-basic).
/// Text fields may contain HTML; see ApodMapper for the clean version served by this API.
/// </summary>
public sealed record NasaApodItem
{
    [JsonPropertyName("date")]
    public DateOnly Date { get; init; }

    [JsonPropertyName("post_id")]
    public long? PostId { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }

    /// <summary>URL of the APOD article on science.nasa.gov.</summary>
    [JsonPropertyName("permalink")]
    public string? Permalink { get; init; }

    /// <summary>"image", "video" or "iframe".</summary>
    [JsonPropertyName("media_type")]
    public string? MediaType { get; init; }

    /// <summary>Explanation as HTML (links, &lt;strong&gt; labels).</summary>
    [JsonPropertyName("explanation")]
    public string? Explanation { get; init; }

    /// <summary>Credit as HTML.</summary>
    [JsonPropertyName("credit")]
    public string? Credit { get; init; }

    [JsonPropertyName("copyright")]
    public string? Copyright { get; init; }

    [JsonPropertyName("alt")]
    public string? Alt { get; init; }

    /// <summary>Article URL (same as permalink), not the image.</summary>
    [JsonPropertyName("url")]
    public string? Url { get; init; }

    /// <summary>Full-size featured image (for videos: a still frame), when available.</summary>
    [JsonPropertyName("hdurl")]
    public string? HdUrl { get; init; }

    /// <summary>Full APOD Basic HTML page; holds the &lt;video&gt;/&lt;iframe&gt; source for non-image media.</summary>
    [JsonPropertyName("basic_html")]
    public string? BasicHtml { get; init; }
}
