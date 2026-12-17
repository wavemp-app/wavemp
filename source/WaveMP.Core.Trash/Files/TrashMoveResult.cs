using WaveMP.Data.Entities;

namespace WaveMP.Core.Trash.Files;

/// <summary>
/// The outcome of a move into the trash: the entries of the moved files, or why nothing was moved.
/// </summary>
public sealed record TrashMoveResult(TrashMoveStatus Status, IReadOnlyList<TrashedFile> Files)
{
    public bool IsMoved => Status == TrashMoveStatus.Moved;

    public static TrashMoveResult Failure(TrashMoveStatus status)
    {
        return new TrashMoveResult(status, []);
    }
}

/// <summary>
/// What a move into the trash did. Except for <see cref="Moved"/>, every file stayed where it was.
/// </summary>
public enum TrashMoveStatus
{
    /// <summary>
    /// All files are in the trash.
    /// </summary>
    Moved,

    /// <summary>
    /// The media source is unknown or its folder is not there.
    /// </summary>
    SourceUnavailable,

    /// <summary>
    /// One of the files does not exist.
    /// </summary>
    FileMissing,

    /// <summary>
    /// A path is not safe, the media folder cannot be written or the entries could not be saved.
    /// </summary>
    Failed,
}
