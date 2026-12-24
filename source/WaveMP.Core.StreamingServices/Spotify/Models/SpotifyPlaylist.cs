namespace WaveMP.Core.StreamingServices.Spotify.Models;

/// <summary>
/// A playlist in the library of the account at Spotify.
/// </summary>
/// <param name="Id">The Spotify ID.</param>
/// <param name="Uri">The Spotify URI that plays it.</param>
/// <param name="Name">The name.</param>
/// <param name="Owner">The name of its owner.</param>
/// <param name="TrackCount">The number of its songs.</param>
/// <param name="Image">Its artwork, if any.</param>
/// <param name="ExternalUrl">The page of the playlist at Spotify, if any.</param>
/// <param name="OwnerId">The Spotify user ID of its owner, if Spotify names it.</param>
/// <param name="Collaborative">Whether its owner lets others change it.</param>
public sealed record SpotifyPlaylist(
    string Id,
    string Uri,
    string Name,
    string? Owner,
    int TrackCount,
    SpotifyImage? Image,
    string? ExternalUrl,
    string? OwnerId = null,
    bool Collaborative = false);
