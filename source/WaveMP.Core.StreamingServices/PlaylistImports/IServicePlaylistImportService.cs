using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.StreamingServices.Results;

namespace WaveMP.Core.StreamingServices.PlaylistImports;

/// <summary>
/// Imports playlists of the streaming services of a profile: lists the playlists of the account (with the saved songs
/// on Spotify) and reads the songs of the chosen ones (title, artists, album, duration, ISRC if the service names it)
/// for the preview of <see cref="IPlaylistImportService"/>; the import itself is the same as for files. Only
/// metadata is read through the official APIs; no audio is downloaded or cached.
/// </summary>
public interface IServicePlaylistImportService
{
    /// <summary>
    /// The id of the saved songs of a Spotify account; no Spotify ID has a hyphen.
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
}
