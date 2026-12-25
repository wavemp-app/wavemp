using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.StreamingServices.Results;

namespace WaveMP.Core.StreamingServices.PlaylistImports;

/// <summary>
/// Imports playlists of the streaming services of a profile: lists the playlists of the account (with the saved songs
/// on Spotify and the liked music on YouTube) and reads the songs of the chosen ones (title, artists, album, duration,
/// ISRC if the service names it) for the preview of <see cref="IPlaylistImportService"/>; the import itself is the
/// same as for files. Only metadata is read through the official APIs; no audio or video is downloaded or cached.
/// </summary>
public interface IServicePlaylistImportService
{
    /// <summary>
    /// The id of the saved songs of a Spotify account and of the liked music of a YouTube account. No Spotify ID has a
    /// hyphen, and a YouTube playlist ID starts with a fixed prefix in capitals (e.g. <c>PL</c>).
    /// </summary>
    const string LikedSongsId = "liked-songs";

    /// <summary>
    /// A page of the playlists of the Spotify account of the profile; the first page starts with its saved songs.
    /// </summary>
    Task<StreamingResult<ServicePlaylistPage>> ListSpotifyAsync(
        Guid userId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The playlists of the Spotify account with their songs, compared with the library. A preview with a status
    /// other than <see cref="PlaylistFileStatus.Ok"/> has no songs or more than an import takes.
    /// </summary>
    Task<StreamingResult<PlaylistImportPreview>> PreviewSpotifyAsync(
        Guid userId,
        IReadOnlyList<string> playlistIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// A page of the playlists of the library of the user at Apple Music.
    /// </summary>
    /// <param name="userId">The profile.</param>
    /// <param name="musicUserToken">The Music User Token of the sign-in through MusicKit; never stored.</param>
    /// <param name="offset">Number of playlists to skip.</param>
    /// <param name="limit">Size of the page.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    Task<StreamingResult<ServicePlaylistPage>> ListAppleMusicAsync(
        Guid userId,
        string musicUserToken,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The playlists of the library at Apple Music with their songs, compared with the library of WaveMP.
    /// </summary>
    Task<StreamingResult<PlaylistImportPreview>> PreviewAppleMusicAsync(
        Guid userId,
        string musicUserToken,
        IReadOnlyList<string> playlistIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// A page of the playlists of the YouTube account of the profile (those of YouTube Music are YouTube playlists);
    /// the first page starts with its liked music (id <see cref="LikedSongsId"/>), if YouTube names the liked videos
    /// of the account.
    /// </summary>
    /// <param name="userId">The profile.</param>
    /// <param name="pageToken">The token of the page, as the previous page named it; <c>null</c> for the first.</param>
    /// <param name="limit">The number of playlists of the page.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    Task<StreamingResult<ServicePlaylistPage>> ListYouTubeAsync(
        Guid userId,
        string? pageToken,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The playlists of the YouTube account with their songs, derived from the data of their videos (see
    /// <see cref="YouTube.YouTubeSongs"/>) and compared with the library. The liked music holds only the liked videos
    /// of the category Music; the other playlists hold all their videos.
    /// </summary>
    Task<StreamingResult<PlaylistImportPreview>> PreviewYouTubeAsync(
        Guid userId,
        IReadOnlyList<string> playlistIds,
        CancellationToken cancellationToken = default);
}
