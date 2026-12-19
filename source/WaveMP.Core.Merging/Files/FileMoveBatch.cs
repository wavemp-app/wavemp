using Microsoft.Extensions.Logging;
using WaveMP.Core.Organizing.Files;

namespace WaveMP.Core.Merging.Files;

/// <summary>
/// Moves files one after the other without ever replacing a file (see <see cref="INoReplaceFileMover"/>), all or
/// none: if one move fails, the files moved before go back to their places.
/// </summary>
internal sealed class FileMoveBatch(INoReplaceFileMover mover, ILogger logger)
{
    private readonly List<(string From, string To)> _done = [];

    /// <summary>
    /// Moves the files in their order. Returns the status of the first move that failed (the files moved before are
    /// back then), or <see cref="FileMoveStatus.Moved"/>.
    /// </summary>
    public FileMoveStatus MoveAll(IEnumerable<(string From, string To)> moves)
    {
        foreach ((string from, string to) in moves)
        {
            FileMoveResult result = mover.Move(from, to);
            if (!result.IsMoved)
            {
                logger.LogWarning(
                    "The file {From} could not be moved to {To}: {Status} (error {Error})",
                    from,
                    to,
                    result.Status,
                    result.ErrorNumber);
                Undo();
                return result.Status;
            }

            _done.Add((from, to));
        }

        return FileMoveStatus.Moved;
    }

    /// <summary>
    /// Moves the files moved so far back to their places, the last one first.
    /// </summary>
    public void Undo()
    {
        for (int index = _done.Count - 1; index >= 0; index--)
        {
            (string from, string to) = _done[index];
            FileMoveResult result = mover.Move(to, from);
            if (!result.IsMoved)
            {
                logger.LogError(
                    "The file {To} could not be moved back to {From}: {Status}; the next scan finds it there",
                    to,
                    from,
                    result.Status);
            }
        }

        _done.Clear();
    }
}
