using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

internal sealed class ProtectedFileRepository(WaveMpDbContext dbContext) : IProtectedFileRepository
{
    public Task<Page<ProtectedFileRow>> ListAsync(
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return dbContext.MediaFiles.AsNoTracking()
            .Where(file => file.Issue == MediaFileIssue.Protected
                && (file.Kind == MediaFileKind.Audio || file.Kind == MediaFileKind.Video))
            .OrderBy(file => file.Source!.Name)
            .ThenBy(file => file.RelativePath)
            .ThenBy(file => file.Id)
            .Select(file => new ProtectedFileRow(
                file.Id,
                file.SourceId,
                file.Source!.Name,
                file.RelativePath,
                file.DirectoryPath,
                file.FileName,
                file.Kind,
                file.Size,
                file.FirstSeenAt,
                file.Tags.Title,
                file.Tags.Artist,
                file.TrackId,
                file.Track != null ? file.Track.Title : null))
            .ToPageAsync(offset, limit, cancellationToken);
    }
}
