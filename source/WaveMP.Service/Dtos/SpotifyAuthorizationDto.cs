namespace WaveMP.Service.Dtos;

/// <summary>
/// The page at Spotify on which the user allows WaveMP to control the account.
/// </summary>
public sealed class SpotifyAuthorizationDto
{
    /// <summary>
    /// The address to open in the browser. Spotify sends the browser back to the redirect address with
    /// <c>code</c> and <c>state</c> (or <c>error</c>) in the query.
    /// </summary>
    public required Uri Url { get; init; }

    /// <summary>
    /// Until when the answer of Spotify is accepted (ConnectSpotify).
    /// </summary>
    public required DateTimeOffset ExpiresAt { get; init; }
}
