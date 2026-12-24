using System.Text.Json;

namespace WaveMP.Core.StreamingServices.AppleMusic;

/// <summary>
/// How the Apple Music API answered a request.
/// </summary>
public enum AppleMusicApiOutcome
{
    /// <summary>
    /// Success; the body holds the answer.
    /// </summary>
    Ok,

    /// <summary>
    /// Apple refused the developer token or the Music User Token (401 or 403); the user signs in again.
    /// </summary>
    Unauthorized,

    /// <summary>
    /// The item does not exist (404).
    /// </summary>
    NotFound,

    /// <summary>
    /// Too many requests (429); see <see cref="AppleMusicApiResponse.RetryAfter"/>.
    /// </summary>
    RateLimited,

    /// <summary>
    /// Apple Music cannot be reached, failed or did not understand the request.
    /// </summary>
    Unavailable,
}

/// <summary>
/// An answer of the Apple Music API.
/// </summary>
/// <param name="Outcome">How it answered.</param>
/// <param name="Body">The JSON of the answer; an empty object without content.</param>
/// <param name="RetryAfter">With <see cref="AppleMusicApiOutcome.RateLimited"/>: the wait Apple asked for.</param>
public sealed record AppleMusicApiResponse(
    AppleMusicApiOutcome Outcome,
    JsonElement Body,
    TimeSpan? RetryAfter = null)
{
    /// <summary>
    /// An empty JSON object, the body of answers without content.
    /// </summary>
    public static JsonElement EmptyBody { get; } = JsonDocument.Parse("{}").RootElement.Clone();

    public static AppleMusicApiResponse Of(AppleMusicApiOutcome outcome)
    {
        return new AppleMusicApiResponse(outcome, EmptyBody);
    }
}
