using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.YouTube.Models;

namespace WaveMP.Core.StreamingServices.YouTube;

/// <summary>
/// The YouTube account of a profile as far as the import of its playlists needs it: its channel, its playlists (those
/// of YouTube Music are YouTube playlists) and their videos. Everything goes through the official YouTube Data API v3
/// with read access only; nothing of a video or its audio is downloaded, and nothing of the account is stored. Every
/// request costs the project 1 unit of its daily quota.
/// </summary>
public interface IYouTubeLibrary
{
    /// <summary>
    /// The most playlists or videos of one page the API returns.
    /// </summary>
    const int MaxPageSize = 50;

    /// <summary>
    /// The channel of the account with the id of its liked videos.
    /// </summary>
    Task<StreamingResult<YouTubeAccount>> GetAccountAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// A page of the playlists of the account; an account without a channel has none.
    /// </summary>
    /// <param name="userId">The profile.</param>
    /// <param name="pageToken">The token of the page, as the previous page named it; <c>null</c> for the first.</param>
    /// <param name="limit">The size of the page, at most <see cref="MaxPageSize"/>.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    Task<StreamingResult<YouTubePage<YouTubePlaylist>>> GetPlaylistsAsync(
        Guid userId,
        string? pageToken,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// A playlist with its title; <see cref="StreamingStatus.NotFound"/> if YouTube does not name it to the account.
    /// </summary>
    Task<StreamingResult<YouTubePlaylist>> GetPlaylistAsync(
        Guid userId,
        string playlistId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// A page of the videos of a playlist with their data, in the order of the playlist (two requests: the items of
    /// the playlist and the data of their videos). Deleted and private videos are left out, so a page may hold fewer
    /// videos than the playlist items it covers.
    /// </summary>
    Task<StreamingResult<YouTubePage<YouTubeVideo>>> GetPlaylistVideosAsync(
        Guid userId,
        string playlistId,
        string? pageToken,
        CancellationToken cancellationToken = default);
}
