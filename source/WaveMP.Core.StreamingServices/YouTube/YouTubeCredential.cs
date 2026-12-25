namespace WaveMP.Core.StreamingServices.YouTube;

/// <summary>
/// What WaveMP keeps of a connected Google account: the refresh token and the client ID of the OAuth client it was
/// issued to (a refresh token only works with its client). Secret: <see cref="ToString"/> never shows the token.
/// </summary>
public sealed record YouTubeCredential(string ClientId, string RefreshToken)
{
    public override string ToString()
    {
        return $"{nameof(YouTubeCredential)} ({ClientId}; token hidden)";
    }
}
