using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Merging.Duplicates;

/// <summary>
/// The duplicate suggestions of the review area: the possible duplicates of a song (same media source, same artist,
/// same normalized title, durations within the tolerance of the library check, see
/// <see cref="ITrackDuplicateRepository"/>), and the songs the admin marked as "not the same song", which are never
/// suggested again until the admin takes it back.
/// </summary>
public interface ITrackDuplicateService
{
    /// <summary>
    /// The possible duplicates of a song; <c>null</c> if the song does not exist.
    /// </summary>
    Task<Page<TrackDuplicate>?> ListDuplicatesAsync(
        Guid trackId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The songs marked as "not the same song" as the song, newest first; <c>null</c> if the song does not exist.
    /// </summary>
    Task<Page<TrackDuplicateRow>?> ListDistinctionsAsync(
        Guid trackId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks two songs as "not the same song", e.g. when the admin dismisses a suggestion; a pair that is marked
    /// already stays as it is.
    /// </summary>
    Task<TrackDistinctionStatus> MarkDistinctAsync(
        Guid trackId,
        Guid otherTrackId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes back that two songs are "not the same song", so they may be suggested as duplicates again.
    /// </summary>
    Task<TrackDistinctionStatus> UnmarkDistinctAsync(
        Guid trackId,
        Guid otherTrackId,
        CancellationToken cancellationToken = default);
}
