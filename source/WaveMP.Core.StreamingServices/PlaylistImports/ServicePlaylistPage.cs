namespace WaveMP.Core.StreamingServices.PlaylistImports;

/// <summary>
/// A page of the playlists of a streaming service.
/// </summary>
/// <param name="Items">The playlists of the page.</param>
/// <param name="NextOffset">The offset of the next page of a service that pages by offset (Spotify, Apple Music);
/// <c>null</c> on the last page.</param>
/// <param name="NextPageToken">The token of the next page of a service that pages by token (YouTube); <c>null</c> on
/// the last page.</param>
public sealed record ServicePlaylistPage(
    IReadOnlyList<ServicePlaylist> Items,
    int? NextOffset,
    string? NextPageToken = null);
