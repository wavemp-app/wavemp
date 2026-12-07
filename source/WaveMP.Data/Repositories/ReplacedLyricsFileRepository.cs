using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

internal sealed class ReplacedLyricsFileRepository(WaveMpDbContext dbContext) : IReplacedLyricsFileRepository
{
    public async Task AddAsync(ReplacedLyricsFile file, CancellationToken cancellationToken = default)
    {
        dbContext.ReplacedLyricsFiles.Add(file);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            dbContext.Entry(file).State = EntityState.Detached;
        }
    }

    public async Task<IReadOnlyList<ReplacedLyricsFile>> ListInFolderAsync(
        Guid sourceId,
        string directoryPath,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.ReplacedLyricsFiles.AsNoTracking()
            .Where(file => file.SourceId == sourceId && file.DirectoryPath == directoryPath)
            .OrderByDescending(file => file.ReplacedAt)
            .ThenByDescending(file => file.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<ReplacedLyricsFile?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.ReplacedLyricsFiles.AsNoTracking()
            .FirstOrDefaultAsync(file => file.Id == id, cancellationToken);
    }
}
