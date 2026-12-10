using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Lets the entries of replaced pictures and lyrics follow moves of files in the media folder (see
/// <see cref="ReplacedFilesMove"/>). The entries are loaded tracked and changed; the caller saves them in the
/// transaction of the moves.
/// </summary>
internal static class ReplacedFilesFollower
{
    /// <summary>
    /// Changes the place of the entries the moves concern, with one query per table for all moves (and one more for
    /// the files of the old folders of folder moves). Each entry follows at most one move: the first one, in the
    /// order of the moves, that concerns its place before the moves; an entry that a move of the same unit of work
    /// changed already is left as it is. Returns the number of changed entries.
    /// </summary>
    public static async Task<int> FollowAsync(
        WaveMpDbContext dbContext,
        IReadOnlyList<ReplacedFilesMove> moves,
        CancellationToken cancellationToken)
    {
        ReplacedFilesMove[] changing = [.. moves.Where(move => move.ChangesPlace)];
        if (changing.Length == 0)
        {
            return 0;
        }

        // Loaded by source and folder, narrowed to the exact pairs in memory; old folders are few per call.
        Guid[] sourceIds = [.. changing.Select(move => move.FromSourceId).Distinct()];
        string[] folders = [.. changing.Select(move => move.FromDirectoryPath).Distinct(StringComparer.Ordinal)];
        List<ReplacedPicture> pictures = await dbContext.ReplacedPictures.AsTracking()
            .Where(picture => sourceIds.Contains(picture.SourceId) && folders.Contains(picture.DirectoryPath))
            .ToListAsync(cancellationToken);
        List<ReplacedLyricsFile> lyrics = await dbContext.ReplacedLyricsFiles.AsTracking()
            .Where(file => sourceIds.Contains(file.SourceId) && folders.Contains(file.DirectoryPath))
            .ToListAsync(cancellationToken);
        if (pictures.Count == 0 && lyrics.Count == 0)
        {
            return 0;
        }

        ILookup<(Guid SourceId, string DirectoryPath), string> staying =
            await StayingBaseNamesAsync(dbContext, changing, cancellationToken);
        int changed = 0;
        foreach (ReplacedPicture picture in pictures.Where(picture => IsUnchanged(dbContext, picture)))
        {
            if (MoveOf(changing, staying, picture.SourceId, picture.DirectoryPath, picture.FileName) is { } move)
            {
                picture.SourceId = move.ToSourceId;
                picture.DirectoryPath = move.ToDirectoryPath;
                picture.FileName = FileNameAt(move, picture.FileName);
                changed++;
            }
        }

        foreach (ReplacedLyricsFile file in lyrics.Where(file => IsUnchanged(dbContext, file)))
        {
            if (MoveOf(changing, staying, file.SourceId, file.DirectoryPath, file.FileName) is { } move)
            {
                file.SourceId = move.ToSourceId;
                file.DirectoryPath = move.ToDirectoryPath;
                file.FileName = FileNameAt(move, file.FileName);
                changed++;
            }
        }

        return changed;
    }

    /// <summary>
    /// The base names of the files of the library still in the old folders of the folder moves: their entries stay
    /// with them.
    /// </summary>
    private static async Task<ILookup<(Guid SourceId, string DirectoryPath), string>> StayingBaseNamesAsync(
        WaveMpDbContext dbContext,
        IReadOnlyList<ReplacedFilesMove> moves,
        CancellationToken cancellationToken)
    {
        ReplacedFilesMove[] folderMoves = [.. moves.Where(move => move.IsFolder)];
        List<(Guid SourceId, string DirectoryPath, string BaseName)> files = [];
        if (folderMoves.Length > 0)
        {
            Guid[] sourceIds = [.. folderMoves.Select(move => move.FromSourceId).Distinct()];
            string[] folders =
                [.. folderMoves.Select(move => move.FromDirectoryPath).Distinct(StringComparer.Ordinal)];
            files.AddRange((await dbContext.MediaFiles.AsNoTracking()
                    .Where(file => sourceIds.Contains(file.SourceId) && folders.Contains(file.DirectoryPath))
                    .Select(file => new { file.SourceId, file.DirectoryPath, file.BaseName })
                    .ToListAsync(cancellationToken))
                .Select(file => (file.SourceId, file.DirectoryPath, file.BaseName)));
        }

        return files.ToLookup(file => (file.SourceId, file.DirectoryPath), file => file.BaseName);
    }

    /// <summary>
    /// The first move that concerns an entry at the place, or <c>null</c>.
    /// </summary>
    private static ReplacedFilesMove? MoveOf(
        IReadOnlyList<ReplacedFilesMove> moves,
        ILookup<(Guid SourceId, string DirectoryPath), string> staying,
        Guid sourceId,
        string directoryPath,
        string fileName)
    {
        string baseName = Path.GetFileNameWithoutExtension(fileName);
        return moves.FirstOrDefault(move => move.FromSourceId == sourceId
            && string.Equals(move.FromDirectoryPath, directoryPath, StringComparison.Ordinal)
            && (move.FromBaseName is { } songBaseName
                ? string.Equals(baseName, songBaseName, StringComparison.OrdinalIgnoreCase)
                : !staying[(sourceId, directoryPath)].Contains(baseName, StringComparer.OrdinalIgnoreCase)));
    }

    private static bool IsUnchanged(WaveMpDbContext dbContext, object entry)
    {
        return dbContext.Entry(entry).State == EntityState.Unchanged;
    }

    private static string FileNameAt(ReplacedFilesMove move, string fileName)
    {
        return move.ToBaseName is { } baseName ? baseName + Path.GetExtension(fileName) : fileName;
    }
}
