using WaveMP.Data.Entities;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

/// <summary>
/// The entries of the files in the trash (see <see cref="TrashedFile"/>). Nothing is tracked.
/// </summary>
public interface ITrashedFileRepository
{
    /// <summary>
    /// Adds the entries of one move into the trash, all or none.
    /// </summary>
    Task AddAsync(IReadOnlyList<TrashedFile> files, CancellationToken cancellationToken = default);

    /// <summary>
    /// The entry with the id, or <c>null</c>.
    /// </summary>
    Task<TrashedFile?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// One page of the entries, sorted.
    /// </summary>
    Task<Page<TrashedFile>> ListAsync(TrashedFileListQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// All entries, the oldest first.
    /// </summary>
    Task<IReadOnlyList<TrashedFile>> ListAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The number of the entries and the size of their files together.
    /// </summary>
    Task<TrashedFileSummary> SummarizeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the entries with the ids; unknown ids are skipped. Returns how many were removed.
    /// </summary>
    Task<int> RemoveAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);
}
