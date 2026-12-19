using WaveMP.Data.Entities;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Possible duplicates of songs and the pairs of songs the admin marked as "not the same song" (see
/// <see cref="TrackDistinction"/>). A possible duplicate of a song is another song of the same media source with the
/// same artist and the same normalized title (see <see cref="Texts.NameKeys"/>) whose duration differs by at most a
/// tolerance, unless the two are marked as "not the same song". Songs without artist, title or duration have none.
/// </summary>
public interface ITrackDuplicateRepository
{
    /// <summary>
    /// The song itself, or <c>null</c> if it does not exist.
    /// </summary>
    Task<TrackDuplicateRow?> FindAsync(Guid trackId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The possible duplicates of a song, sorted by title, artist and id.
    /// </summary>
    Task<Page<TrackDuplicateRow>> ListDuplicatesAsync(
        Guid trackId,
        TimeSpan tolerance,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The songs marked as "not the same song" as the song, newest first, with how and when they were marked.
    /// </summary>
    Task<Page<TrackDuplicateRow>> ListDistinctionsAsync(
        Guid trackId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// All pairs of songs marked as "not the same song", for the library check.
    /// </summary>
    Task<IReadOnlyList<(Guid FirstTrackId, Guid SecondTrackId)>> ListDistinctionPairsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks two songs as "not the same song" and removes the problems of the library check that name them as
    /// possible duplicates of each other. A pair that is marked already stays as it is. Returns whether it was new.
    /// </summary>
    Task<bool> AddDistinctionAsync(
        Guid trackId,
        Guid otherTrackId,
        TrackDistinctionOrigin origin,
        DateTimeOffset createdAt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes back that two songs are "not the same song". Returns whether the pair was marked.
    /// </summary>
    Task<bool> RemoveDistinctionAsync(
        Guid trackId,
        Guid otherTrackId,
        CancellationToken cancellationToken = default);
}
