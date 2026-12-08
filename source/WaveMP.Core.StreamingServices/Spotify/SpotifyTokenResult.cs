namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// What the accounts service of Spotify answered to a request for a token.
/// </summary>
public enum SpotifyTokenStatus
{
    /// <summary>
    /// The service issued a token.
    /// </summary>
    Issued,

    /// <summary>
    /// The service rejected the request: the code, the refresh token or the app is not valid (any more).
    /// </summary>
    Rejected,

    /// <summary>
    /// The service cannot be reached or gave no usable answer.
    /// </summary>
    Unavailable,
}

/// <summary>
/// A token of the accounts service of Spotify. Secret: <see cref="ToString"/> never shows the tokens.
/// </summary>
/// <param name="Status">What the service answered.</param>
/// <param name="AccessToken">The access token for the Web API; set with
/// <see cref="SpotifyTokenStatus.Issued"/>.</param>
/// <param name="ExpiresAt">When the access token expires.</param>
/// <param name="RefreshToken">A new refresh token, if the service issued one.</param>
public sealed record SpotifyTokenResult(
    SpotifyTokenStatus Status,
    string? AccessToken = null,
    DateTimeOffset ExpiresAt = default,
    string? RefreshToken = null)
{
    public static SpotifyTokenResult Rejected { get; } = new(SpotifyTokenStatus.Rejected);

    public static SpotifyTokenResult Unavailable { get; } = new(SpotifyTokenStatus.Unavailable);

    public override string ToString()
    {
        return $"{nameof(SpotifyTokenResult)} ({Status}; tokens hidden)";
    }
}
