using WaveMP.Data.Entities;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

/// <summary>
/// The ripped CDs with their tracks (see <see cref="CdRip"/>); the queue of the rips lives here, so it survives a
/// restart. Nothing is tracked; every rip is read with its tracks in their order.
/// </summary>
public interface ICdRipRepository
{
    /// <summary>
    /// Adds a rip with its tracks.
    /// </summary>
    Task AddAsync(CdRip rip, CancellationToken cancellationToken = default);

    /// <summary>
    /// The rip with the id, or <c>null</c>.
    /// </summary>
    Task<CdRip?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// One page of the rips, the newest first.
    /// </summary>
    Task<Page<CdRip>> ListAsync(CdRipListQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes all values of the rip and of its tracks. Returns <c>false</c> if the rip no longer exists.
    /// </summary>
    Task<bool> UpdateAsync(CdRip rip, CancellationToken cancellationToken = default);

    /// <summary>
    /// The rips with one of the statuses, the longest unchanged first.
    /// </summary>
    Task<IReadOnlyList<CdRip>> ListByStatusAsync(
        IReadOnlyCollection<CdRipStatus> statuses,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The rips with one of the statuses that did not change since <paramref name="before"/>.
    /// </summary>
    Task<IReadOnlyList<CdRip>> ListUnchangedSinceAsync(
        IReadOnlyCollection<CdRipStatus> statuses,
        DateTimeOffset before,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether a rip has one of the statuses.
    /// </summary>
    Task<bool> AnyAsync(IReadOnlyCollection<CdRipStatus> statuses, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the rip with its tracks; their imports stay. Returns <c>false</c> if it was gone.
    /// </summary>
    Task<bool> RemoveAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// The album of a song, or <c>null</c> if the song is gone or has none.
    /// </summary>
    Task<Guid?> FindAlbumOfTrackAsync(Guid trackId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether the album shows a picture already: a picture file the scan found for it or a cover in the data folder.
    /// </summary>
    Task<bool> AlbumHasPictureAsync(Guid albumId, CancellationToken cancellationToken = default);
}
