using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

internal sealed class CdRipRepository(WaveMpDbContext dbContext) : ICdRipRepository
{
    public async Task AddAsync(CdRip rip, CancellationToken cancellationToken = default)
    {
        dbContext.CdRips.Add(rip);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            Detach(rip);
        }
    }

    public async Task<CdRip?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return Sorted(await WithTracks().FirstOrDefaultAsync(rip => rip.Id == id, cancellationToken));
    }

    public async Task<Page<CdRip>> ListAsync(CdRipListQuery query, CancellationToken cancellationToken = default)
    {
        IQueryable<CdRip> rips = WithTracks();
        if (query.UserId is { } userId)
        {
            rips = rips.Where(rip => rip.UserId == userId);
        }

        Page<CdRip> page = await rips
            .OrderByDescending(rip => rip.CreatedAt)
            .ThenByDescending(rip => rip.Id)
            .ToPageAsync(query.Offset, query.Limit, cancellationToken);
        foreach (CdRip rip in page.Items)
        {
            Sorted(rip);
        }

        return page;
    }

    public Task<bool> UpdateAsync(CdRip rip, CancellationToken cancellationToken = default)
    {
        IExecutionStrategy strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(
            async token =>
            {
                // The rip and its tracks change together.
                await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(token);
                int updated = await dbContext.CdRips
                    .Where(entry => entry.Id == rip.Id)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(entry => entry.Status, rip.Status)
                            .SetProperty(entry => entry.Stage, rip.Stage)
                            .SetProperty(entry => entry.ErrorCode, rip.ErrorCode)
                            .SetProperty(entry => entry.LookupStatus, rip.LookupStatus)
                            .SetProperty(entry => entry.MetadataSource, rip.MetadataSource)
                            .SetProperty(entry => entry.ReleaseId, rip.ReleaseId)
                            .SetProperty(entry => entry.AlbumTitle, rip.AlbumTitle)
                            .SetProperty(entry => entry.AlbumArtist, rip.AlbumArtist)
                            .SetProperty(entry => entry.CoverStatus, rip.CoverStatus)
                            .SetProperty(entry => entry.AlbumId, rip.AlbumId)
                            .SetProperty(entry => entry.UpdatedAt, rip.UpdatedAt)
                            .SetProperty(entry => entry.CompletedAt, rip.CompletedAt),
                        token);
                if (updated == 0)
                {
                    return false;
                }

                foreach (CdRipTrack track in rip.Tracks)
                {
                    await dbContext.CdRipTracks
                        .Where(entry => entry.RipId == rip.Id && entry.Number == track.Number)
                        .ExecuteUpdateAsync(
                            setters => setters
                                .SetProperty(entry => entry.WavBytes, track.WavBytes)
                                .SetProperty(entry => entry.Title, track.Title)
                                .SetProperty(entry => entry.Artist, track.Artist)
                                .SetProperty(entry => entry.ImportId, track.ImportId),
                            token);
                }

                await transaction.CommitAsync(token);
                return true;
            },
            cancellationToken);
    }

    public async Task<IReadOnlyList<CdRip>> ListByStatusAsync(
        IReadOnlyCollection<CdRipStatus> statuses,
        int limit,
        CancellationToken cancellationToken = default)
    {
        List<CdRip> rips = await WithTracks()
            .Where(rip => statuses.Contains(rip.Status))
            .OrderBy(rip => rip.UpdatedAt)
            .ThenBy(rip => rip.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
        rips.ForEach(rip => Sorted(rip));
        return rips;
    }

    public async Task<IReadOnlyList<CdRip>> ListUnchangedSinceAsync(
        IReadOnlyCollection<CdRipStatus> statuses,
        DateTimeOffset before,
        CancellationToken cancellationToken = default)
    {
        List<CdRip> rips = await WithTracks()
            .Where(rip => statuses.Contains(rip.Status) && rip.UpdatedAt < before)
            .OrderBy(rip => rip.UpdatedAt)
            .ThenBy(rip => rip.Id)
            .ToListAsync(cancellationToken);
        rips.ForEach(rip => Sorted(rip));
        return rips;
    }

    public Task<bool> AnyAsync(
        IReadOnlyCollection<CdRipStatus> statuses,
        CancellationToken cancellationToken = default)
    {
        return dbContext.CdRips.AnyAsync(rip => statuses.Contains(rip.Status), cancellationToken);
    }

    public async Task<bool> RemoveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await dbContext.CdRips.Where(rip => rip.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;
    }

    public Task<Guid?> FindAlbumOfTrackAsync(Guid trackId, CancellationToken cancellationToken = default)
    {
        return dbContext.Tracks.AsNoTracking()
            .Where(track => track.Id == trackId)
            .Select(track => track.AlbumId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> AlbumHasPictureAsync(Guid albumId, CancellationToken cancellationToken = default)
    {
        return await dbContext.Covers.AnyAsync(cover => cover.AlbumId == albumId, cancellationToken)
            || await dbContext.OnlineCovers.AnyAsync(cover => cover.AlbumId == albumId, cancellationToken);
    }

    private IQueryable<CdRip> WithTracks()
    {
        return dbContext.CdRips.AsNoTracking().Include(rip => rip.Tracks).AsSplitQuery();
    }

    private static CdRip? Sorted(CdRip? rip)
    {
        rip?.Tracks.Sort((left, right) => left.Number.CompareTo(right.Number));
        return rip;
    }

    private void Detach(CdRip rip)
    {
        dbContext.Entry(rip).State = EntityState.Detached;
        foreach (CdRipTrack track in rip.Tracks)
        {
            dbContext.Entry(track).State = EntityState.Detached;
        }
    }
}
