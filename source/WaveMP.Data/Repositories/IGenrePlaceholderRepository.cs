namespace WaveMP.Data.Repositories;

/// <summary>
/// Applies the placeholder genres of the library (genres such as "Music" that say nothing about the music) to the
/// stored tracks, without reading any file: the scan applies them to the folders it writes, this to all others.
/// </summary>
public interface IGenrePlaceholderRepository
{
    /// <summary>
    /// Takes the genre from every track whose genre is a placeholder, gives every track without genre whose tags name
    /// a genre that is no placeholder (any more) that genre again (the genre with its normalized name, otherwise a new
    /// one named as in the tags), and removes the genres no track has any more. The tags are those of the primary
    /// audio file of the track, of a track with a video only those of its primary video. All in one transaction.
    /// </summary>
    /// <param name="placeholderKeys">The normalized names (see <see cref="Texts.NameKeys"/>) of the placeholders.
    /// </param>
    /// <param name="cancellationToken">Aborts the change.</param>
    Task<GenrePlaceholderChanges> ApplyAsync(
        IReadOnlySet<string> placeholderKeys,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// What <see cref="IGenrePlaceholderRepository.ApplyAsync"/> changed.
/// </summary>
/// <param name="Cleared">Tracks that lost a placeholder genre.</param>
/// <param name="Restored">Tracks that got the genre of their tags again.</param>
/// <param name="RemovedGenres">Genres removed because no track has them any more.</param>
public sealed record GenrePlaceholderChanges(int Cleared, int Restored, int RemovedGenres);
