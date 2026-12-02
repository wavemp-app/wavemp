using Microsoft.Extensions.Logging;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Scanning.Upgrades;

/// <summary>
/// Sets the sort keys of the existing artists, albums, genres, moods and tracks once, on the start after the migration
/// that added them (see <see cref="ISortKeyUpgradeRepository"/>). A failed upgrade changes nothing and is repeated on
/// the next start.
/// </summary>
public sealed class SortKeyUpgrader(
    ISortKeyUpgradeRepository repository,
    TimeProvider timeProvider,
    ILogger<SortKeyUpgrader> logger)
{
    /// <summary>
    /// Runs the upgrade if it is pending. Returns the number of entries, or <c>null</c> if nothing was pending.
    /// </summary>
    public async Task<int?> RunAsync(CancellationToken cancellationToken = default)
    {
        if (!await repository.IsPendingAsync(cancellationToken))
        {
            return null;
        }

        int count = await repository.ApplyAsync(timeProvider.GetUtcNow(), cancellationToken);
        logger.LogInformation("Set the sort keys of {Count} artists, albums, genres, moods and tracks", count);
        return count;
    }
}
