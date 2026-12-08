namespace WaveMP.Service.Dtos;

/// <summary>
/// A playlist in the library of the Spotify account.
/// </summary>
public sealed class SpotifyPlaylistDto
{
    public required string Id { get; init; }

    /// <summary>
    /// The Spotify URI that plays it (SendSpotifyCommand, <c>contextUri</c>).
    /// </summary>
    public required string Uri { get; init; }

    public required string Name { get; init; }

    /// <summary>
    /// The name of its owner.
    /// </summary>
    public string? Owner { get; init; }

    public required int TrackCount { get; init; }

    public SpotifyImageDto? Image { get; init; }

    public Uri? ExternalUrl { get; init; }
}
