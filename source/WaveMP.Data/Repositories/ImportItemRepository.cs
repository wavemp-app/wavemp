using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

internal sealed class ImportItemRepository(WaveMpDbContext dbContext) : IImportItemRepository
{
    public async Task AddAsync(ImportItem item, CancellationToken cancellationToken = default)
    {
        dbContext.ImportItems.Add(item);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            dbContext.Entry(item).State = EntityState.Detached;
        }
    }

    public Task<ImportItem?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.ImportItems.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
    }

    public Task<Page<ImportItem>> ListAsync(ImportItemListQuery query, CancellationToken cancellationToken = default)
    {
        IQueryable<ImportItem> items = dbContext.ImportItems.AsNoTracking();
        if (query.UserId is { } userId)
        {
            items = items.Where(item => item.UserId == userId);
        }

        if (query.Statuses is { Count: > 0 } statuses)
        {
            items = items.Where(item => statuses.Contains(item.Status));
        }

        return items
            .OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .ToPageAsync(query.Offset, query.Limit, cancellationToken);
    }

    public async Task<bool> UpdateAsync(ImportItem item, CancellationToken cancellationToken = default)
    {
        int updated = await dbContext.ImportItems
            .Where(entry => entry.Id == item.Id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(entry => entry.FileName, item.FileName)
                    .SetProperty(entry => entry.OriginPath, item.OriginPath)
                    .SetProperty(entry => entry.FailedPath, item.FailedPath)
                    .SetProperty(entry => entry.Kind, item.Kind)
                    .SetProperty(entry => entry.Size, item.Size)
                    .SetProperty(entry => entry.ReceivedBytes, item.ReceivedBytes)
                    .SetProperty(entry => entry.Status, item.Status)
                    .SetProperty(entry => entry.Stage, item.Stage)
                    .SetProperty(entry => entry.ErrorCode, item.ErrorCode)
                    .SetProperty(entry => entry.SourceId, item.SourceId)
                    .SetProperty(entry => entry.TargetPath, item.TargetPath)
                    .SetProperty(entry => entry.TrackId, item.TrackId)
                    .SetProperty(entry => entry.DuplicateTrackId, item.DuplicateTrackId)
                    .SetProperty(entry => entry.LookupStatus, item.LookupStatus)
                    .SetProperty(entry => entry.LookupScore, item.LookupScore)
                    .SetProperty(entry => entry.LookupRecordingId, item.LookupRecordingId)
                    .SetProperty(entry => entry.UpdatedAt, item.UpdatedAt)
                    .SetProperty(entry => entry.CompletedAt, item.CompletedAt),
                cancellationToken);
        return updated > 0;
    }

    public async Task<IReadOnlyList<ImportItem>> ListByStatusAsync(
        IReadOnlyCollection<ImportStatus> statuses,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.ImportItems.AsNoTracking()
            .Where(item => statuses.Contains(item.Status))
            .OrderBy(item => item.UpdatedAt)
            .ThenBy(item => item.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ImportItem>> ListUnchangedSinceAsync(
        IReadOnlyCollection<ImportStatus> statuses,
        DateTimeOffset before,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.ImportItems.AsNoTracking()
            .Where(item => statuses.Contains(item.Status) && item.UpdatedAt < before)
            .OrderBy(item => item.UpdatedAt)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> RemoveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await dbContext.ImportItems.Where(item => item.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;
    }

    public async Task<Guid?> FindSimilarTrackAsync(
        string artistKey,
        string titleKey,
        TimeSpan duration,
        TimeSpan tolerance,
        CancellationToken cancellationToken = default)
    {
        TimeSpan shortest = duration - tolerance;
        TimeSpan longest = duration + tolerance;
        var candidates = await dbContext.Tracks.AsNoTracking()
            .Where(track => track.NormalizedTitle == titleKey
                && track.Artist != null
                && track.Artist.NormalizedName == artistKey
                && track.Duration != null
                && track.Duration >= shortest
                && track.Duration <= longest)
            .Select(track => new { track.Id, Duration = track.Duration!.Value })
            .ToListAsync(cancellationToken);
        return candidates
            .OrderBy(candidate => (candidate.Duration - duration).Duration())
            .ThenBy(candidate => candidate.Id)
            .Select(candidate => (Guid?)candidate.Id)
            .FirstOrDefault();
    }

    public Task<Guid?> FindTrackOfFileAsync(
        Guid sourceId,
        string relativePath,
        CancellationToken cancellationToken = default)
    {
        return dbContext.MediaFiles.AsNoTracking()
            .Where(file => file.SourceId == sourceId && file.RelativePath == relativePath)
            .Select(file => file.TrackId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> TrackHasFileOfKindAsync(
        Guid trackId,
        MediaFileKind kind,
        CancellationToken cancellationToken = default)
    {
        return dbContext.MediaFiles.AsNoTracking()
            .AnyAsync(file => file.TrackId == trackId && file.Kind == kind, cancellationToken);
    }

    public async Task<IReadOnlyList<string>> ListOriginPathsAsync(
        ImportOrigin origin,
        IReadOnlyCollection<ImportStatus> statuses,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.ImportItems.AsNoTracking()
            .Where(item => item.Origin == origin && statuses.Contains(item.Status) && item.OriginPath != null)
            .Select(item => item.OriginPath!)
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountAsync(
        ImportOrigin origin,
        IReadOnlyCollection<ImportStatus> statuses,
        CancellationToken cancellationToken = default)
    {
        return dbContext.ImportItems
            .CountAsync(item => item.Origin == origin && statuses.Contains(item.Status), cancellationToken);
    }
}
