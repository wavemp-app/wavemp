namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// What WaveMP keeps of a connected Spotify account: the refresh token and the client ID of the developer app it was
/// issued to (a refresh token only works with its app). Secret: <see cref="ToString"/> never shows the token.
/// </summary>
public sealed record SpotifyCredential(string ClientId, string RefreshToken)
{
    public override string ToString()
    {
        return $"{nameof(SpotifyCredential)} ({ClientId}; token hidden)";
    }
}
