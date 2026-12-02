using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

internal sealed class ReplacedPictureRepository(WaveMpDbContext dbContext) : IReplacedPictureRepository
{
    public async Task AddAsync(IReadOnlyList<ReplacedPicture> pictures, CancellationToken cancellationToken = default)
    {
        if (pictures.Count == 0)
        {
            return;
        }

        dbContext.ReplacedPictures.AddRange(pictures);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            foreach (ReplacedPicture picture in pictures)
            {
                dbContext.Entry(picture).State = EntityState.Detached;
            }
        }
    }

    public async Task<IReadOnlyList<ReplacedPicture>> ListInFolderAsync(
        Guid sourceId,
        string directoryPath,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.ReplacedPictures.AsNoTracking()
            .Where(picture => picture.SourceId == sourceId && picture.DirectoryPath == directoryPath)
            .OrderByDescending(picture => picture.ReplacedAt)
            .ThenByDescending(picture => picture.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<ReplacedPicture?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.ReplacedPictures.AsNoTracking()
            .FirstOrDefaultAsync(picture => picture.Id == id, cancellationToken);
    }
}
