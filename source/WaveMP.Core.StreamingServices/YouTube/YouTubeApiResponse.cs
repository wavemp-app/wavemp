using System.Text.Json;

namespace WaveMP.Core.StreamingServices.YouTube;

/// <summary>
/// How the YouTube Data API answered a request.
/// </summary>
public enum YouTubeApiOutcome
{
    /// <summary>
    /// Success; the body holds the answer.
    /// </summary>
    Ok,

    /// <summary>
    /// The access token is not valid (any more).
    /// </summary>
    Unauthorized,

    /// <summary>
    /// The YouTube Data API is not enabled in the Google Cloud project of the OAuth client.
    /// </summary>
    NotEnabled,

    /// <summary>
    /// Not allowed for this account or item (any other 403).
    /// </summary>
    Forbidden,

    /// <summary>
    /// The playlist or channel does not exist (404).
    /// </summary>
    NotFound,

    /// <summary>
    /// The daily quota of the project is used up or the requests come too fast (403 with a quota reason, or 429).
    /// </summary>
    RateLimited,

    /// <summary>
    /// The API cannot be reached, failed or did not understand the request.
    /// </summary>
    Unavailable,
}

/// <summary>
/// An answer of the YouTube Data API.
/// </summary>
/// <param name="Outcome">How it answered.</param>
/// <param name="Body">The JSON of the answer; an empty object without content.</param>
/// <param name="RetryAfter">With <see cref="YouTubeApiOutcome.RateLimited"/>: the wait the API asked for, if
/// any.</param>
public sealed record YouTubeApiResponse(YouTubeApiOutcome Outcome, JsonElement Body, TimeSpan? RetryAfter = null)
{
    /// <summary>
    /// An empty JSON object, the body of answers without content.
    /// </summary>
    public static JsonElement EmptyBody { get; } = JsonDocument.Parse("{}").RootElement.Clone();

    public static YouTubeApiResponse Of(YouTubeApiOutcome outcome)
    {
        return new YouTubeApiResponse(outcome, EmptyBody);
    }
}
