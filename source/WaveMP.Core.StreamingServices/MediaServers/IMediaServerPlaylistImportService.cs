using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.StreamingServices.PlaylistImports;
using WaveMP.Core.StreamingServices.Results;

namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// Imports the playlists of the media servers of a profile: lists the playlists of songs of the account and reads the
/// songs of the chosen ones (title, artists, album, duration and the path of the file) for the preview of
/// <see cref="IPlaylistImportService"/>, which finds them in the library by the path first, then by their tags. The
/// import itself is the same as for files and streaming services; another import of the same playlist updates it.
/// Optionally the ratings and plays the server counts for the songs of the playlists are taken over as well. Nothing is
/// changed on the server, and no audio is read.
/// </summary>
public interface IMediaServerPlaylistImportService
{
    /// <summary>
    /// Largest page of playlists.
    /// </summary>
    const int MaxPageSize = 100;

    /// <summary>
    /// A page of the playlists of songs of the server; a playlist an earlier import of it created names that playlist.
    /// </summary>
    Task<StreamingResult<ServicePlaylistPage>> ListAsync(
        Guid userId,
        MediaServerKind kind,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The playlists with their songs compared with the library, and the ratings and plays an import of statistics
    /// would take over. A preview with a status other than <see cref="PlaylistFileStatus.Ok"/> has no songs or more
    /// than an import takes. Nothing is stored.
    /// </summary>
    Task<StreamingResult<MediaServerImportPreview>> PreviewAsync(
        Guid userId,
        MediaServerKind kind,
        IReadOnlyList<string> playlistIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the playlists again and takes over the ratings and plays of their songs the library has: a rating only for
    /// a song the profile has not rated, the plays so the profile has as many imported plays as the server counts
    /// (never fewer than before). Returns what was taken over; more playlists, songs or plays than an import takes give
    /// the status <see cref="PlaylistFileStatus.TooLarge"/> and change nothing.
    /// </summary>
    /// <exception cref="WaveMP.Data.Repositories.UserNotFoundException">The profile was deleted.</exception>
    Task<StreamingResult<MediaServerStatisticsResult>> ImportStatisticsAsync(
        Guid userId,
        MediaServerKind kind,
        IReadOnlyList<string> playlistIds,
        MediaServerStatisticsParts parts,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// The result of an import of statistics.
/// </summary>
/// <param name="Status">Ok, or <see cref="PlaylistFileStatus.TooLarge"/> for more playlists, songs or plays than an
/// import takes.</param>
/// <param name="Statistics">What was taken over.</param>
public sealed record MediaServerStatisticsResult(PlaylistFileStatus Status, MediaServerStatistics? Statistics);
