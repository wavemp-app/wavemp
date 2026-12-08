namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// The developer app of a profile at Spotify. Secret: <see cref="ToString"/> never shows the client secret.
/// </summary>
/// <param name="ClientId">The client ID.</param>
/// <param name="ClientSecret">The client secret.</param>
public sealed record SpotifyApp(string ClientId, string ClientSecret)
{
    public override string ToString()
    {
        return $"{nameof(SpotifyApp)} ({ClientId}; secret hidden)";
    }
}
