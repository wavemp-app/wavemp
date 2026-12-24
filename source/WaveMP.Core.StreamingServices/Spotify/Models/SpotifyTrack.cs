namespace WaveMP.Core.StreamingServices.Spotify.Models;

/// <summary>
/// A song (or episode) at Spotify.
/// </summary>
/// <param name="Id">The Spotify ID.</param>
/// <param name="Uri">The Spotify URI that plays it, e.g. <c>spotify:track:...</c>.</param>
/// <param name="Name">The title.</param>
/// <param name="Artists">The names of its artists (of an episode: the show).</param>
/// <param name="Album">The name of its album (of an episode: the show), if any.</param>
/// <param name="Duration">The length.</param>
/// <param name="Image">The artwork of its album, if any.</param>
/// <param name="IsPlayable">Whether Spotify can play it for the account (e.g. not in its country).</param>
/// <param name="ExternalUrl">The page of the song at Spotify, if any.</param>
/// <param name="Isrc">The International Standard Recording Code of the song, if Spotify names it.</param>
public sealed record SpotifyTrack(
    string Id,
    string Uri,
    string Name,
    IReadOnlyList<string> Artists,
    string? Album,
    TimeSpan Duration,
    SpotifyImage? Image,
    bool IsPlayable,
    string? ExternalUrl,
    string? Isrc = null);
