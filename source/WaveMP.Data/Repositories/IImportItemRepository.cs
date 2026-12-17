using WaveMP.Data.Entities;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

/// <summary>
/// The entries of the import pipeline (see <see cref="ImportItem"/>); the queue of the pipeline lives here, so it
/// survives a restart. Nothing is tracked.
/// </summary>
public interface IImportItemRepository
{
    Task AddAsync(ImportItem item, CancellationToken cancellationToken = default);

    /// <summary>
    /// The entry with the id, or <c>null</c>.
    /// </summary>
    Task<ImportItem?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// One page of the entries, the newest first.
    /// </summary>
    Task<Page<ImportItem>> ListAsync(ImportItemListQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes all values of an entry. Returns <c>false</c> if the entry no longer exists.
    /// </summary>
    Task<bool> UpdateAsync(ImportItem item, CancellationToken cancellationToken = default);

    /// <summary>
    /// The entries with one of the statuses, the longest unchanged first.
    /// </summary>
    Task<IReadOnlyList<ImportItem>> ListByStatusAsync(
        IReadOnlyCollection<ImportStatus> statuses,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The entries with one of the statuses that did not change since <paramref name="before"/>.
    /// </summary>
    Task<IReadOnlyList<ImportItem>> ListUnchangedSinceAsync(
        IReadOnlyCollection<ImportStatus> statuses,
        DateTimeOffset before,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the entry. Returns <c>false</c> if it did not exist.
    /// </summary>
    Task<bool> RemoveAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// A song of the library by an artist and with a title of the same name keys (see <see cref="Texts.NameKeys"/>)
    /// whose duration differs by at most <paramref name="tolerance"/>, the closest first; <c>null</c> if there is
    /// none.
    /// </summary>
    Task<Guid?> FindSimilarTrackAsync(
        string artistKey,
        string titleKey,
        TimeSpan duration,
        TimeSpan tolerance,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The song of the media file at a path of a media source; <c>null</c> if the library has no such file or the file
    /// belongs to no song.
    /// </summary>
    Task<Guid?> FindTrackOfFileAsync(
        Guid sourceId,
        string relativePath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether the song has a media file of the kind (audio or video).
    /// </summary>
    Task<bool> TrackHasFileOfKindAsync(Guid trackId, MediaFileKind kind, CancellationToken cancellationToken = default);

    /// <summary>
    /// The places in the import folder (see <see cref="ImportItem.OriginPath"/>) of the entries of an origin with one
    /// of the statuses.
    /// </summary>
    Task<IReadOnlyList<string>> ListOriginPathsAsync(
        ImportOrigin origin,
        IReadOnlyCollection<ImportStatus> statuses,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The number of entries of an origin with one of the statuses.
    /// </summary>
    Task<int> CountAsync(
        ImportOrigin origin,
        IReadOnlyCollection<ImportStatus> statuses,
        CancellationToken cancellationToken = default);
}
