namespace WaveMP.Data.Repositories;

/// <summary>
/// The upgrade of an existing library to the sort keys of <see cref="Texts.SortGroups"/>, which the service runs once
/// after the migration that added them (see <see cref="Entities.DataUpgrade.SortKeys"/>). New and renamed entries get
/// their keys when they are saved; this sets them for the entries that existed before.
/// </summary>
public interface ISortKeyUpgradeRepository
{
    /// <summary>
    /// Whether the upgrade is pending: the migration added it and it has not finished yet.
    /// </summary>
    Task<bool> IsPendingAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets the sort group of every artist, album, genre and mood from its normalized name or title, and the normalized
    /// title and sort group of every track from its title, and marks the upgrade as finished, all in one transaction,
    /// so a failure changes nothing and the next start tries again. Only these keys are written: names, titles and
    /// everything else stay as they are. Returns the number of entries.
    /// </summary>
    Task<int> ApplyAsync(DateTimeOffset now, CancellationToken cancellationToken = default);
}
