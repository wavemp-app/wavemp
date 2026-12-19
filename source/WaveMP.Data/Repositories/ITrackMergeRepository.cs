namespace WaveMP.Data.Repositories;

/// <summary>
/// Reads and writes what merging songs and splitting a song change in the database. The files themselves are moved by
/// the caller before.
/// </summary>
public interface ITrackMergeRepository
{
    /// <summary>
    /// The songs with these ids with their files and the counts of their data, in the order of
    /// <paramref name="trackIds"/>; unknown ids are left out.
    /// </summary>
    Task<IReadOnlyList<TrackMergeSong>> GetSongsAsync(
        IReadOnlyList<Guid> trackIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether a file of the library or a song lies in the folder with this base name, without regard to case.
    /// </summary>
    Task<bool> IsBaseNameTakenAsync(
        Guid sourceId,
        string directoryPath,
        string baseName,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes a merge (see <see cref="TrackMergeChanges"/>) in one transaction.
    /// </summary>
    Task MergeAsync(TrackMergeChanges changes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes a split (see <see cref="TrackSplitChanges"/>) in one transaction.
    /// </summary>
    Task SplitAsync(TrackSplitChanges changes, CancellationToken cancellationToken = default);
}
