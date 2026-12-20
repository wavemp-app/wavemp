using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// The lyrics files of the media folder that admins replaced (see <see cref="ReplacedLyricsFile"/>). Nothing is
/// tracked. Entries are only ever added here, and their place moves along with the files (see
/// <see cref="ReplacedFilesMove"/>); only the clean-up of the library removes them (see
/// <see cref="ILibraryCleanupRepository"/>).
/// </summary>
public interface IReplacedLyricsFileRepository
{
    /// <summary>
    /// Adds the entry of the copy of one replacement.
    /// </summary>
    Task AddAsync(ReplacedLyricsFile file, CancellationToken cancellationToken = default);

    /// <summary>
    /// The replaced lyrics files of a folder of a source, the latest first.
    /// </summary>
    Task<IReadOnlyList<ReplacedLyricsFile>> ListInFolderAsync(
        Guid sourceId,
        string directoryPath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The replaced lyrics file with the id, or <c>null</c>.
    /// </summary>
    Task<ReplacedLyricsFile?> FindAsync(Guid id, CancellationToken cancellationToken = default);
}
