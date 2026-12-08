using System.Text.Json;

namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// How the Web API of Spotify answered a request.
/// </summary>
public enum SpotifyApiOutcome
{
    /// <summary>
    /// Success; the body holds the answer (an empty object for answers without content).
    /// </summary>
    Ok,

    /// <summary>
    /// The access token is not valid (any more).
    /// </summary>
    Unauthorized,

    /// <summary>
    /// The account needs Premium (403 with reason <c>PREMIUM_REQUIRED</c>).
    /// </summary>
    PremiumRequired,

    /// <summary>
    /// Not allowed for this account, item or device (any other 403).
    /// </summary>
    Forbidden,

    /// <summary>
    /// No device is active (404 with reason <c>NO_ACTIVE_DEVICE</c>).
    /// </summary>
    NoActiveDevice,

    /// <summary>
    /// The item does not exist (any other 404).
    /// </summary>
    NotFound,

    /// <summary>
    /// Too many requests (429); see <see cref="SpotifyApiResponse.RetryAfter"/>.
    /// </summary>
    RateLimited,

    /// <summary>
    /// Spotify cannot be reached, failed or did not understand the request.
    /// </summary>
    Unavailable,
}

/// <summary>
/// An answer of the Web API of Spotify.
/// </summary>
/// <param name="Outcome">How it answered.</param>
/// <param name="Body">The JSON of the answer; an empty object without content.</param>
/// <param name="RetryAfter">With <see cref="SpotifyApiOutcome.RateLimited"/>: the wait Spotify asked for.</param>
public sealed record SpotifyApiResponse(SpotifyApiOutcome Outcome, JsonElement Body, TimeSpan? RetryAfter = null)
{
    /// <summary>
    /// An empty JSON object, the body of answers without content.
    /// </summary>
    public static JsonElement EmptyBody { get; } = JsonDocument.Parse("{}").RootElement.Clone();

    public static SpotifyApiResponse Of(SpotifyApiOutcome outcome)
    {
        return new SpotifyApiResponse(outcome, EmptyBody);
    }
}
