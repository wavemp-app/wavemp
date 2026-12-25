namespace WaveMP.Core.StreamingServices.MediaServers.Models;

/// <summary>
/// A song of a playlist of a media server, as the server names it, with what the account did with it.
/// </summary>
/// <param name="ItemId">The id of the song at the server; the same song in two playlists has the same id.</param>
/// <param name="Title">The title.</param>
/// <param name="Artists">The artists of the song; empty if unknown.</param>
/// <param name="Album">The album, if known.</param>
/// <param name="Duration">The duration, if known.</param>
/// <param name="Path">The path of its file on the server, if the server names it; the songs of the library are found by
/// it first.</param>
/// <param name="Rating">The rating of the account in stars (1 to 5); <c>null</c> if not rated.</param>
/// <param name="PlayCount">How often the account played it; <c>null</c> if the server does not say.</param>
/// <param name="LastPlayedAt">When the account played it the last time, if the server says.</param>
public sealed record MediaServerSong(
    string ItemId,
    string Title,
    IReadOnlyList<string> Artists,
    string? Album,
    TimeSpan? Duration,
    string? Path,
    int? Rating = null,
    int? PlayCount = null,
    DateTimeOffset? LastPlayedAt = null);

/// <summary>
/// A playlist of a media server with its songs.
/// </summary>
/// <param name="Name">The name of the playlist.</param>
/// <param name="Songs">The songs in their order; items that are no songs (e.g. videos) are left out.</param>
/// <param name="TooLarge">Whether the playlist has more songs than the import may still read; then
/// <paramref name="Songs"/> is incomplete.</param>
public sealed record MediaServerPlaylistSongs(string Name, IReadOnlyList<MediaServerSong> Songs, bool TooLarge);
