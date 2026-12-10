using WaveMP.Data.Repositories;

namespace WaveMP.Core.Scanning.Moves;

/// <summary>
/// Finds the folders a scan saw renamed or moved, so the kept copies of the replaced pictures of the folder (e.g. the
/// earlier covers of its album) follow it like its songs (see <see cref="ReplacedFilesMove.ForFolder"/>). A folder
/// moved when it is gone and every song the scan kept at a new place (see <see cref="TrackMovePlanner"/>) went from
/// it into one and the same folder; in every doubt the copies stay where they are.
/// </summary>
public static class ReplacedFolderMoves
{
    /// <param name="moves">The songs the scan found at a new place.</param>
    /// <param name="adopted">The ids of the tracks the scan kept at their new place.</param>
    /// <param name="deleted">The folders of the scan that are gone, by source.</param>
    public static IReadOnlyList<ReplacedFilesMove> Of(
        TrackMoves moves,
        IReadOnlySet<Guid> adopted,
        IReadOnlySet<(Guid SourceId, string DirectoryPath)> deleted)
    {
        ArgumentNullException.ThrowIfNull(moves);
        ArgumentNullException.ThrowIfNull(adopted);
        ArgumentNullException.ThrowIfNull(deleted);
        return [.. moves.Moves
            .Where(move => adopted.Contains(move.TrackId)
                && deleted.Contains((move.OldSourceId, move.OldDirectoryPath)))
            .GroupBy(move => (move.OldSourceId, move.OldDirectoryPath))
            .Select(folder => (
                From: folder.Key,
                To: folder.Select(move => (move.SourceId, DirectoryPath: DirectoryOf(move.RelativePath)))
                    .Distinct()
                    .ToArray()))
            .Where(folder => folder.To.Length == 1)
            .Select(folder => ReplacedFilesMove.ForFolder(
                folder.From.OldSourceId,
                folder.From.OldDirectoryPath,
                folder.To[0].SourceId,
                folder.To[0].DirectoryPath))
            .Where(move => move.ChangesPlace)
            .OrderBy(move => move.FromSourceId)
            .ThenBy(move => move.FromDirectoryPath, StringComparer.Ordinal)];
    }

    private static string DirectoryOf(string relativePath)
    {
        int slash = relativePath.LastIndexOf('/');
        return slash < 0 ? string.Empty : relativePath[..slash];
    }
}
