namespace WaveMP.Core.StreamingServices.Spotify.Models;

/// <summary>
/// An album at Spotify.
/// </summary>
/// <param name="Id">The Spotify ID.</param>
/// <param name="Uri">The Spotify URI that plays it.</param>
/// <param name="Name">The name.</param>
/// <param name="Artists">The names of its artists.</param>
/// <param name="TrackCount">The number of its songs.</param>
/// <param name="Year">The year it was released, if known.</param>
/// <param name="Image">Its artwork, if any.</param>
/// <param name="ExternalUrl">The page of the album at Spotify, if any.</param>
public sealed record SpotifyAlbum(
    string Id,
    string Uri,
    string Name,
    IReadOnlyList<string> Artists,
    int TrackCount,
    int? Year,
    SpotifyImage? Image,
    string? ExternalUrl);
