namespace WaveMP.Core.StreamingServices.PlaylistImports;

/// <summary>
/// A page of the playlists of a streaming service.
/// </summary>
/// <param name="Items">The playlists of the page.</param>
/// <param name="NextOffset">The offset of the next page; <c>null</c> on the last page.</param>
public sealed record ServicePlaylistPage(IReadOnlyList<ServicePlaylist> Items, int? NextOffset);
