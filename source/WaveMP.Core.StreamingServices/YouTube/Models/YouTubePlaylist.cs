namespace WaveMP.Core.StreamingServices.YouTube.Models;

/// <summary>
/// A playlist of YouTube, as YouTube Music keeps its playlists.
/// </summary>
/// <param name="Id">The playlist ID.</param>
/// <param name="Name">The title.</param>
/// <param name="Owner">The name of the channel it belongs to.</param>
/// <param name="ItemCount">The number of its videos, if YouTube names it.</param>
/// <param name="ThumbnailUrl">The address of a small thumbnail (HTTPS), if any.</param>
public sealed record YouTubePlaylist(string Id, string Name, string? Owner, int? ItemCount, string? ThumbnailUrl);
