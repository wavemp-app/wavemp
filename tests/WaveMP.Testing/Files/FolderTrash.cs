using WaveMP.Core.Trash.Files;
using WaveMP.Data.Entities;

namespace WaveMP.Testing.Files;

/// <summary>
/// A trash of the media folder of a test: moves the files into <c>.wavemp-trash</c> of the folder like the real trash
/// and keeps the entries in memory.
/// </summary>
public sealed class FolderTrash(string rootPath) : IMediaFileTrash
{
    private int _moves;

    /// <summary>
    /// The files in the trash.
    /// </summary>
    public List<TrashedFile> Files { get; } = [];

    /// <summary>
    /// Makes every move fail with this status.
    /// </summary>
    public TrashMoveStatus? FailWith { get; set; }

    public string FullPathOf(TrashedFile file)
    {
        return Path.Combine(rootPath, TrashFolder.Name, file.TrashPath.Replace('/', Path.DirectorySeparatorChar));
    }

    public Task<TrashMoveResult> MoveAsync(
        Guid sourceId,
        IReadOnlyList<string> relativePaths,
        TrashReason reason,
        CancellationToken cancellationToken = default)
    {
        if (FailWith is { } status)
        {
            return Task.FromResult(TrashMoveResult.Failure(status));
        }

        string moveName = $"move-{++_moves}";
        List<TrashedFile> moved = [];
        foreach (string path in relativePaths)
        {
            TrashedFile file = new()
            {
                Id = Guid.NewGuid(),
                SourceId = sourceId,
                OriginalPath = path,
                TrashPath = moveName + "/" + path,
                Size = new FileInfo(FullPath(path)).Length,
                Reason = reason,
                TrashedAt = DateTimeOffset.UtcNow,
            };
            Directory.CreateDirectory(Path.GetDirectoryName(FullPathOf(file))!);
            File.Move(FullPath(path), FullPathOf(file));
            moved.Add(file);
        }

        Files.AddRange(moved);
        return Task.FromResult(new TrashMoveResult(TrashMoveStatus.Moved, moved));
    }

    public Task<int> PutBackAsync(IReadOnlyList<TrashedFile> files, CancellationToken cancellationToken = default)
    {
        int count = 0;
        foreach (TrashedFile file in files.Where(file => !File.Exists(FullPath(file.OriginalPath))))
        {
            File.Move(FullPathOf(file), FullPath(file.OriginalPath));
            Files.RemoveAll(entry => entry.Id == file.Id);
            count++;
        }

        return Task.FromResult(count);
    }

    private string FullPath(string relativePath)
    {
        return Path.Combine(rootPath, relativePath.Replace('/', Path.DirectorySeparatorChar));
    }
}
