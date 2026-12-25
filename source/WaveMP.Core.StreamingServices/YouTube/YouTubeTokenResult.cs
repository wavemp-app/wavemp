namespace WaveMP.Core.StreamingServices.YouTube;

/// <summary>
/// What the token endpoint of Google answered.
/// </summary>
public enum YouTubeTokenStatus
{
    /// <summary>
    /// Google issued a token.
    /// </summary>
    Issued,

    /// <summary>
    /// Google rejected the request: the code, the refresh token or the client is not valid (any more).
    /// </summary>
    Rejected,

    /// <summary>
    /// Google cannot be reached or gave no usable answer.
    /// </summary>
    Unavailable,
}

/// <summary>
/// A token of Google. Secret: <see cref="ToString"/> never shows the tokens.
/// </summary>
/// <param name="Status">What Google answered.</param>
/// <param name="AccessToken">The access token for the YouTube Data API; set with
/// <see cref="YouTubeTokenStatus.Issued"/>.</param>
/// <param name="ExpiresAt">When the access token expires.</param>
/// <param name="RefreshToken">A refresh token, if Google issued one (on the first exchange of a code).</param>
public sealed record YouTubeTokenResult(
    YouTubeTokenStatus Status,
    string? AccessToken = null,
    DateTimeOffset ExpiresAt = default,
    string? RefreshToken = null)
{
    public static YouTubeTokenResult Rejected { get; } = new(YouTubeTokenStatus.Rejected);

    public static YouTubeTokenResult Unavailable { get; } = new(YouTubeTokenStatus.Unavailable);

    public override string ToString()
    {
        return $"{nameof(YouTubeTokenResult)} ({Status}; tokens hidden)";
    }
}
