namespace WaveMP.Core.StreamingServices.MediaServers.Models;

/// <summary>
/// A playlist of songs of a media server.
/// </summary>
/// <param name="Id">The id at the server.</param>
/// <param name="Name">The name.</param>
/// <param name="SongCount">The number of its items, if the server names it.</param>
/// <param name="Owner">The user it belongs to, if the server names one (Subsonic).</param>
public sealed record MediaServerPlaylist(string Id, string Name, int? SongCount = null, string? Owner = null);

/// <summary>
/// A page of the playlists of a media server.
/// </summary>
/// <param name="Items">The playlists of the page.</param>
/// <param name="HasNext">Whether another page follows.</param>
public sealed record MediaServerPlaylistPage(IReadOnlyList<MediaServerPlaylist> Items, bool HasNext);
