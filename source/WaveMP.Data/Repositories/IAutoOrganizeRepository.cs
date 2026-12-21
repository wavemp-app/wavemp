using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

/// <summary>
/// The queue of automatic organizing (<see cref="AutoOrganizeEntry"/>) and the conflicts it records for the library
/// check (<see cref="LibraryIssueType.OrganizeConflict"/>). Nothing is tracked.
/// </summary>
public interface IAutoOrganizeRepository
{
    /// <summary>
    /// Queues the songs: new entries are added, entries already queued get the new trigger, change and due time (so a
    /// later change moves the time on) and lose their wait reason. Unknown songs are left out. Returns the number of
    /// queued songs.
    /// </summary>
    Task<int> EnqueueAsync(
        IReadOnlyCollection<Guid> trackIds,
        AutoOrganizeTrigger trigger,
        DateTimeOffset changedAt,
        DateTimeOffset dueAt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The ids of the songs of an album.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListAlbumTrackIdsAsync(Guid albumId, CancellationToken cancellationToken = default);

    /// <summary>
    /// One page of the queue with the songs, the next due first.
    /// </summary>
    Task<Page<AutoOrganizeEntryRow>> ListAsync(int offset, int limit, CancellationToken cancellationToken = default);

    /// <summary>
    /// At most <paramref name="count"/> entries that are due at <paramref name="now"/>: those never tried first, then
    /// those tried longest ago, each the oldest due first. So songs that wait do not keep the others from their turn.
    /// </summary>
    Task<IReadOnlyList<AutoOrganizeEntry>> ListDueAsync(
        DateTimeOffset now,
        int count,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// When the next entry is due after <paramref name="after"/>; <c>null</c> if none is. Entries due already (those
    /// that wait) are not counted.
    /// </summary>
    Task<DateTimeOffset?> FindNextDueAtAsync(DateTimeOffset after, CancellationToken cancellationToken = default);

    /// <summary>
    /// Records why the songs were not moved, and when they were tried.
    /// </summary>
    Task SetWaitAsync(
        IReadOnlyCollection<Guid> trackIds,
        AutoOrganizeWaitReason reason,
        DateTimeOffset checkedAt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the entries that were not changed since <c>ChangedAt</c>; an entry queued again meanwhile stays for
    /// another move. Returns the number of removed entries.
    /// </summary>
    Task<int> RemoveAsync(
        IReadOnlyCollection<AutoOrganizeEntry> entries,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes every entry. Returns their number.
    /// </summary>
    Task<int> ClearAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Records for the library check that the files of each song could not be moved, with the conflict; a song listed
    /// already keeps the time it was found first and gets the new conflict.
    /// </summary>
    Task RecordConflictsAsync(
        IReadOnlyDictionary<Guid, OrganizeConflict> conflicts,
        DateTimeOffset detectedAt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the recorded conflicts of the songs: they are where the layout template puts them.
    /// </summary>
    Task ClearConflictsAsync(IReadOnlyCollection<Guid> trackIds, CancellationToken cancellationToken = default);
}
