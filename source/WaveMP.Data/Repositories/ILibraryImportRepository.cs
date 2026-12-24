using WaveMP.Data.Projections;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Takes over the ratings, plays and dates added of the library file of another player for the tracks the import found
/// in the library. Files are never touched. Nothing is tracked.
/// </summary>
public interface ILibraryImportRepository
{
    /// <summary>
    /// Date added, rating and imported plays of the profile for each of the tracks that exists.
    /// </summary>
    Task<IReadOnlyList<ImportedTrackStateRow>> ListTrackStatesAsync(
        Guid userId,
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The normalized names of the playlists of the profile.
    /// </summary>
    Task<IReadOnlyList<string>> ListPlaylistNamesAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes over the values for the profile in one transaction: a rating only for a track without one, the plays in
    /// place of those an earlier import took over (marked as <see cref="Entities.PlayHistoryEntry.Imported"/>), the
    /// date added only if it is earlier. Tracks a scan removed in the meantime are skipped. Each track appears at most
    /// once.
    /// </summary>
    /// <exception cref="UserNotFoundException">The profile does not exist.</exception>
    Task<LibraryImportChange> ApplyAsync(
        Guid userId,
        IReadOnlyList<ImportedTrackValues> tracks,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
}
