namespace WaveMP.Service.Dtos;

/// <summary>
/// An album at Spotify.
/// </summary>
public sealed class SpotifyAlbumDto
{
    public required string Id { get; init; }

    /// <summary>
    /// The Spotify URI that plays it (SendSpotifyCommand, <c>contextUri</c>).
    /// </summary>
    public required string Uri { get; init; }

    public required string Name { get; init; }

    public required IReadOnlyList<string> Artists { get; init; }

    public required int TrackCount { get; init; }

    public int? Year { get; init; }

    public SpotifyImageDto? Image { get; init; }

    public Uri? ExternalUrl { get; init; }
}
