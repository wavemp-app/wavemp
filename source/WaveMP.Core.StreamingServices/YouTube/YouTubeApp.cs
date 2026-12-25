namespace WaveMP.Core.StreamingServices.YouTube;

/// <summary>
/// The OAuth client of the server in its Google Cloud project. Secret: <see cref="ToString"/> never shows the client
/// secret.
/// </summary>
/// <param name="ClientId">The client ID.</param>
/// <param name="ClientSecret">The client secret.</param>
public sealed record YouTubeApp(string ClientId, string ClientSecret)
{
    public override string ToString()
    {
        return $"{nameof(YouTubeApp)} ({ClientId}; secret hidden)";
    }
}
