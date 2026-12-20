using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// The pictures of the media folder that admins replaced (see <see cref="ReplacedPicture"/>). Nothing is tracked.
/// Entries are only ever added here, and their place moves along with the files (see <see cref="ReplacedFilesMove"/>);
/// only the clean-up of the library removes them (see <see cref="ILibraryCleanupRepository"/>).
/// </summary>
public interface IReplacedPictureRepository
{
    /// <summary>
    /// Adds the entries of the copies of one replacement, all or none.
    /// </summary>
    Task AddAsync(IReadOnlyList<ReplacedPicture> pictures, CancellationToken cancellationToken = default);

    /// <summary>
    /// The replaced pictures of a folder of a source, the latest first.
    /// </summary>
    Task<IReadOnlyList<ReplacedPicture>> ListInFolderAsync(
        Guid sourceId,
        string directoryPath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The replaced picture with the id, or <c>null</c>.
    /// </summary>
    Task<ReplacedPicture?> FindAsync(Guid id, CancellationToken cancellationToken = default);
}
