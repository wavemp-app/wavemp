using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

internal sealed class TrashedFileRepository(WaveMpDbContext dbContext) : ITrashedFileRepository
{
    public async Task AddAsync(IReadOnlyList<TrashedFile> files, CancellationToken cancellationToken = default)
    {
        if (files.Count == 0)
        {
            return;
        }

        dbContext.TrashedFiles.AddRange(files);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            foreach (TrashedFile file in files)
            {
                dbContext.Entry(file).State = EntityState.Detached;
            }
        }
    }

    public Task<TrashedFile?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.TrashedFiles.AsNoTracking().FirstOrDefaultAsync(file => file.Id == id, cancellationToken);
    }

    public Task<Page<TrashedFile>> ListAsync(
        TrashedFileListQuery query,
        CancellationToken cancellationToken = default)
    {
        IQueryable<TrashedFile> files = dbContext.TrashedFiles.AsNoTracking();
        IOrderedQueryable<TrashedFile> sorted = query.Sort switch
        {
            TrashedFileSortField.Path => files.OrderBy(file => file.OriginalPath, query.Direction),
            TrashedFileSortField.Size => files.OrderBy(file => file.Size, query.Direction)
                .ThenBy(file => file.OriginalPath),
            _ => files.OrderBy(file => file.TrashedAt, query.Direction)
                .ThenBy(file => file.OriginalPath),
        };
        return sorted
            .ThenBy(file => file.SourceId)
            .ThenBy(file => file.Id)
            .ToPageAsync(query.Offset, query.Limit, cancellationToken);
    }

    public async Task<IReadOnlyList<TrashedFile>> ListAllAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.TrashedFiles.AsNoTracking()
            .OrderBy(file => file.TrashedAt)
            .ThenBy(file => file.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<TrashedFileSummary> SummarizeAsync(CancellationToken cancellationToken = default)
    {
        int count = await dbContext.TrashedFiles.CountAsync(cancellationToken);
        long totalSize = count == 0 ? 0 : await dbContext.TrashedFiles.SumAsync(file => file.Size, cancellationToken);
        return new TrashedFileSummary(count, totalSize);
    }

    public Task<int> RemoveAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        return ids.Count == 0
            ? Task.FromResult(0)
            : dbContext.TrashedFiles.Where(file => ids.Contains(file.Id)).ExecuteDeleteAsync(cancellationToken);
    }
}
