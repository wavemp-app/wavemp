using WaveMP.Core.StreamingServices.AppleMusic.Models;
using WaveMP.Core.StreamingServices.Results;

namespace WaveMP.Core.StreamingServices.AppleMusic;

/// <summary>
/// Reads the playlists of the library of a user at Apple Music through the Apple Music API, with the developer token of
/// the server and the Music User Token of the user (from the sign-in through MusicKit in the browser). Only metadata
/// is read; the token is passed with each call and never stored.
/// </summary>
public interface IAppleMusicLibrary
{
    /// <summary>
    /// The most playlists or songs of one page.
    /// </summary>
    const int MaxPageSize = 100;

    /// <summary>
    /// A page of the playlists of the library. <see cref="StreamingStatus.NotConfigured"/> without a MusicKit key,
    /// <see cref="StreamingStatus.AuthorizationFailed"/> if Apple refuses the token of the user.
    /// </summary>
    Task<StreamingResult<AppleMusicPage<AppleMusicLibraryPlaylist>>> GetPlaylistsAsync(
        string musicUserToken,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// A playlist of the library.
    /// </summary>
    Task<StreamingResult<AppleMusicLibraryPlaylist>> GetPlaylistAsync(
        string musicUserToken,
        string playlistId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// A page of the songs of a playlist of the library; a playlist without songs has an empty page.
    /// </summary>
    Task<StreamingResult<AppleMusicPage<AppleMusicLibrarySong>>> GetPlaylistSongsAsync(
        string musicUserToken,
        string playlistId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);
}
