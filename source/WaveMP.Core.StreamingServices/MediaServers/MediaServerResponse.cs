using System.Text.Json;

namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// How a media server answered a request.
/// </summary>
public enum MediaServerOutcome
{
    /// <summary>
    /// Success; the body holds the answer.
    /// </summary>
    Ok,

    /// <summary>
    /// The server did not accept the token, key or password (401).
    /// </summary>
    Unauthorized,

    /// <summary>
    /// The account may not do it (403).
    /// </summary>
    Forbidden,

    /// <summary>
    /// The item does not exist (404).
    /// </summary>
    NotFound,

    /// <summary>
    /// The server limits the requests (429).
    /// </summary>
    RateLimited,

    /// <summary>
    /// The server cannot be reached, failed, redirected elsewhere or gave no JSON.
    /// </summary>
    Unavailable,
}

/// <summary>
/// An answer of a media server.
/// </summary>
/// <param name="Outcome">How it answered.</param>
/// <param name="Body">The JSON of the answer; an empty object without one.</param>
/// <param name="RetryAfter">With <see cref="MediaServerOutcome.RateLimited"/>: the wait the server asked for.</param>
public sealed record MediaServerResponse(MediaServerOutcome Outcome, JsonElement Body, TimeSpan? RetryAfter = null)
{
    /// <summary>
    /// An empty JSON object, the body of answers without content.
    /// </summary>
    public static JsonElement EmptyBody { get; } = JsonDocument.Parse("{}").RootElement.Clone();

    public static MediaServerResponse Of(MediaServerOutcome outcome)
    {
        return new MediaServerResponse(outcome, EmptyBody);
    }
}
