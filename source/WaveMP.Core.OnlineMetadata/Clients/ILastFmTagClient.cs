namespace WaveMP.Core.OnlineMetadata.Clients;

/// <summary>
/// The top tags of the Last.fm API (read methods that only need the API key of the API account of the server, no
/// signature and no session). The key travels in the form of a POST, never in an address or a log. Requests are sent
/// one after the other, at most 4 per second, and only while the lookup of genres is switched on
/// (<see cref="OnlineGate.GenreLookup"/>).
/// </summary>
public interface ILastFmTagClient
{
    /// <summary>
    /// The top tags of a track (<c>track.getTopTags</c> with autocorrection), the strongest first; an empty list if
    /// Last.fm does not know the track.
    /// </summary>
    Task<OnlineResponse<IReadOnlyList<OnlineGenre>>> GetTrackTagsAsync(
        string artist,
        string title,
        string apiKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The top tags of an artist (<c>artist.getTopTags</c> with autocorrection), the strongest first; an empty list if
    /// Last.fm does not know the artist.
    /// </summary>
    Task<OnlineResponse<IReadOnlyList<OnlineGenre>>> GetArtistTagsAsync(
        string artist,
        string apiKey,
        CancellationToken cancellationToken = default);
}
