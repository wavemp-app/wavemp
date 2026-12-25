using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The playlist of a streaming service an imported playlist was read from. Another import of the same playlist updates
/// the playlist the first one created instead of creating a second one.
/// </summary>
public sealed class PlaylistSourceDto
{
    [Required]
    public required PlaylistSourceServiceDto Service { get; init; }

    /// <summary>
    /// The id of the playlist at the service, as ListSpotifyImportPlaylists, ListAppleMusicImportPlaylists or
    /// ListYouTubeImportPlaylists name it (<c>liked-songs</c> for the saved songs of Spotify and the liked music of
    /// YouTube); for a media server, as PreviewMediaServerPlaylistImport names it (the key of the server, a colon and
    /// the id of the playlist at the server).
    /// </summary>
    [Required]
    [StringLength(255, MinimumLength = 1)]
    public required string Id { get; init; }
}
