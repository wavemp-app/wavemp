using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Handlers;

namespace WaveMP.Core.Scanning.Genres;

/// <summary>
/// Applies a changed list of placeholder genres at once to the whole library (see
/// <see cref="PlaceholderGenreApplier"/>). A change of spelling only (the same normalized names) changes nothing.
/// </summary>
internal sealed class PlaceholderGenreChangeHandler(PlaceholderGenreApplier applier)
    : ISettingsChangeHandler<LibrarySettings>
{
    public async ValueTask OnSettingsChangedAsync(
        LibrarySettings previous,
        LibrarySettings current,
        CancellationToken cancellationToken)
    {
        if (PlaceholderGenres.KeysOf(previous).SetEquals(PlaceholderGenres.KeysOf(current)))
        {
            return;
        }

        await applier.ApplyAsync(current, cancellationToken);
    }
}
