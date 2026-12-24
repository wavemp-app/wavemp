using WaveMP.Data.Projections;

namespace WaveMP.Core.StreamingServices.PlaylistImports;

/// <summary>
/// A playlist of a streaming service that can be imported.
/// </summary>
/// <param name="Id">The id of the playlist at the service, or <see cref="IServicePlaylistImportService.LikedSongsId"/>
/// for the saved songs.</param>
/// <param name="Kind">A playlist or the saved songs.</param>
/// <param name="Name">The name; empty for the saved songs.</param>
/// <param name="Owner">The name of its owner, if the service names one.</param>
/// <param name="SongCount">The number of its songs, if the service names it.</param>
/// <param name="ImageUrl">The address of its artwork as a thumbnail, if any.</param>
/// <param name="CanImport">Whether the service lists its songs for the account (Spotify only lists those of the
/// playlists the account owns or collaborates on).</param>
/// <param name="Imported">The playlist of the profile an earlier import of it created, which another import
/// updates.</param>
public sealed record ServicePlaylist(
    string Id,
    ServicePlaylistKind Kind,
    string Name,
    string? Owner,
    int? SongCount,
    string? ImageUrl,
    bool CanImport,
    LinkedPlaylistRow? Imported);
