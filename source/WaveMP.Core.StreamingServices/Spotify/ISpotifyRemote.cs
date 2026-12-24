using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.Spotify.Models;

namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// The Spotify account of a profile as a remote control: what plays, its devices, its playlists and saved songs and
/// albums, and the commands for the playback. Everything goes through the official Web API; WaveMP never receives or
/// stores audio of Spotify and keeps nothing of the library of the account.
/// </summary>
public interface ISpotifyRemote
{
    /// <summary>
    /// The most songs, playlists or albums of one page.
    /// </summary>
    const int MaxPageSize = 50;

    /// <summary>
    /// The most songs one Play command may start.
    /// </summary>
    const int MaxTrackUris = 100;

    Task<StreamingResult<SpotifyAccount>> GetAccountAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<StreamingResult<SpotifyPlayer>> GetPlayerAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<StreamingResult<IReadOnlyList<SpotifyDevice>>> GetDevicesAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<StreamingResult<SpotifyPage<SpotifyPlaylist>>> GetPlaylistsAsync(
        Guid userId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// A playlist with its name and owner.
    /// </summary>
    Task<StreamingResult<SpotifyPlaylist>> GetPlaylistAsync(
        Guid userId,
        string playlistId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The songs of a playlist. Spotify only lists the songs of playlists the account owns or collaborates on; for
    /// others the result is <see cref="StreamingStatus.Restricted"/>, while the playlist itself can still be played.
    /// </summary>
    Task<StreamingResult<SpotifyPage<SpotifyTrack>>> GetPlaylistTracksAsync(
        Guid userId,
        string playlistId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The songs of a playlist for an import: like <see cref="GetPlaylistTracksAsync"/>, but with the local files the
    /// account added to the playlist and without episodes.
    /// </summary>
    Task<StreamingResult<SpotifyPage<SpotifyTrack>>> GetPlaylistSongsAsync(
        Guid userId,
        string playlistId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    Task<StreamingResult<SpotifyPage<SpotifyTrack>>> GetSavedTracksAsync(
        Guid userId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    Task<StreamingResult<SpotifyPage<SpotifyAlbum>>> GetSavedAlbumsAsync(
        Guid userId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The songs of an album; they carry the artwork of the album.
    /// </summary>
    Task<StreamingResult<SpotifyPage<SpotifyTrack>>> GetAlbumTracksAsync(
        Guid userId,
        string albumId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    Task<StreamingResult<StreamingDone>> SendAsync(
        Guid userId,
        SpotifyCommand command,
        CancellationToken cancellationToken = default);
}
