using WaveMP.Data.Entities;

namespace WaveMP.Core.Trash.Files;

/// <summary>
/// Moves files of the media folder into the trash of their media source instead of deleting them. Every part of
/// WaveMP that removes a media or picture file of the media folder goes through here.
/// </summary>
public interface IMediaFileTrash
{
    /// <summary>
    /// Moves the files of a source, given by their paths relative to its folder (with <c>/</c>), into its trash
    /// folder, together in one folder of the move, and records an entry for each. All or none: if one file cannot be
    /// moved or the entries cannot be saved, the files already moved are put back.
    /// </summary>
    Task<TrashMoveResult> MoveAsync(
        Guid sourceId,
        IReadOnlyList<string> relativePaths,
        TrashReason reason,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Undoes a move into the trash, e.g. when the change it was made for failed: puts the files back at their original
    /// paths and removes their entries. A file whose original path is taken again, or that cannot be moved, stays in
    /// the trash with its entry. Returns how many files were put back.
    /// </summary>
    Task<int> PutBackAsync(IReadOnlyList<TrashedFile> files, CancellationToken cancellationToken = default);
}
