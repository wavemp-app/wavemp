using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;

namespace WaveMP.Data.Repositories;

internal sealed class LibraryCleanupRepository(WaveMpDbContext dbContext) : ILibraryCleanupRepository
{
    public async Task<IReadOnlyList<CleanupFileRow>> ListLyricsFilesWithoutTrackAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.MediaFiles.AsNoTracking()
            .Where(file => file.Kind == MediaFileKind.Lyrics && file.TrackId == null)
            .OrderBy(file => file.SourceId)
            .ThenBy(file => file.RelativePath)
            .Select(file => new CleanupFileRow(file.Id, file.SourceId, file.RelativePath, file.Size, file.ModifiedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ReplacedCopyRow>> ListReplacedPictureCopiesAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.ReplacedPictures.AsNoTracking()
            .Select(picture => new ReplacedCopyRow(picture.Id, picture.CopyPath))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ReplacedCopyRow>> ListReplacedLyricsCopiesAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.ReplacedLyricsFiles.AsNoTracking()
            .Select(file => new ReplacedCopyRow(file.Id, file.CopyPath))
            .ToListAsync(cancellationToken);
    }

    public async Task<int> RemoveReplacedPicturesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        return ids.Count == 0
            ? 0
            : await dbContext.ReplacedPictures
                .Where(picture => ids.Contains(picture.Id))
                .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<int> RemoveReplacedLyricsFilesAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        return ids.Count == 0
            ? 0
            : await dbContext.ReplacedLyricsFiles
                .Where(file => ids.Contains(file.Id))
                .ExecuteDeleteAsync(cancellationToken);
    }
}
