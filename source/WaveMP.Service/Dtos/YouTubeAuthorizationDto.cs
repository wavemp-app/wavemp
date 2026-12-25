namespace WaveMP.Service.Dtos;

/// <summary>
/// The page at Google on which the user allows WaveMP to read the YouTube account.
/// </summary>
public sealed class YouTubeAuthorizationDto
{
    /// <summary>
    /// The address to open in the browser. Google sends the browser back to the redirect address with <c>code</c> and
    /// <c>state</c> (or <c>error</c>) in the query.
    /// </summary>
    public required Uri Url { get; init; }

    /// <summary>
    /// Until when the answer of Google is accepted (ConnectYouTube).
    /// </summary>
    public required DateTimeOffset ExpiresAt { get; init; }
}
