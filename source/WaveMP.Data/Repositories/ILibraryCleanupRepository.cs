using WaveMP.Data.Projections;

namespace WaveMP.Data.Repositories;

/// <summary>
/// What the clean-up of the library needs from the database: the lyrics files without a song, the copies of replaced
/// pictures and lyrics, and removing the entries of the copies the clean-up deleted. Nothing is tracked.
/// </summary>
public interface ILibraryCleanupRepository
{
    /// <summary>
    /// The lyrics files (<c>.lrc</c>) of the media folders that belong to no song, ordered by source and path.
    /// </summary>
    Task<IReadOnlyList<CleanupFileRow>> ListLyricsFilesWithoutTrackAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The entries of all copies of replaced pictures.
    /// </summary>
    Task<IReadOnlyList<ReplacedCopyRow>> ListReplacedPictureCopiesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The entries of all copies of replaced lyrics.
    /// </summary>
    Task<IReadOnlyList<ReplacedCopyRow>> ListReplacedLyricsCopiesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the entries of copies of replaced pictures whose copies the clean-up deleted. Returns how many were
    /// removed.
    /// </summary>
    Task<int> RemoveReplacedPicturesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the entries of copies of replaced lyrics whose copies the clean-up deleted. Returns how many were
    /// removed.
    /// </summary>
    Task<int> RemoveReplacedLyricsFilesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);
}
