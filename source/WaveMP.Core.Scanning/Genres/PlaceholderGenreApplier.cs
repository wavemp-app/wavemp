using Microsoft.Extensions.Logging;
using WaveMP.Core.Scanning.Writers;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Scanning.Genres;

/// <summary>
/// Applies the placeholder genres of the library settings (see <see cref="PlaceholderGenres"/>) to the stored tracks
/// without reading any file: a track with a placeholder genre loses it, a track whose genre is no placeholder any more
/// gets it back from its stored tags, and genres without tracks are removed. Runs on start and whenever the admin
/// changes the list; the scan applies the list to the folders it writes itself. Holds the
/// <see cref="LibraryWriteLock"/>, so no folder is written meanwhile.
/// </summary>
public sealed class PlaceholderGenreApplier(
    ISettingsSnapshot<LibrarySettings> settings,
    IGenrePlaceholderRepository repository,
    LibraryWriteLock writeLock,
    ILogger<PlaceholderGenreApplier> logger)
{
    /// <summary>
    /// Applies the current list.
    /// </summary>
    public Task<GenrePlaceholderChanges> ApplyAsync(CancellationToken cancellationToken = default)
    {
        return ApplyAsync(settings.Current, cancellationToken);
    }

    /// <summary>
    /// Applies the list of the given settings.
    /// </summary>
    public async Task<GenrePlaceholderChanges> ApplyAsync(
        LibrarySettings librarySettings,
        CancellationToken cancellationToken = default)
    {
        IReadOnlySet<string> keys = PlaceholderGenres.KeysOf(librarySettings);
        GenrePlaceholderChanges changes;
        using (await writeLock.AcquireAsync(cancellationToken))
        {
            changes = await repository.ApplyAsync(keys, cancellationToken);
        }

        if (changes.Cleared > 0 || changes.Restored > 0 || changes.RemovedGenres > 0)
        {
            logger.LogInformation(
                "Applied {Count} placeholder genres: {Cleared} tracks lost a placeholder genre, {Restored} got their "
                + "genre back, {Removed} genres were removed",
                keys.Count,
                changes.Cleared,
                changes.Restored,
                changes.RemovedGenres);
        }

        return changes;
    }
}
