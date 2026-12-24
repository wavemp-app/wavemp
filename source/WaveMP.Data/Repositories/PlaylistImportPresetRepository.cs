using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Extensions;

namespace WaveMP.Data.Repositories;

internal sealed class PlaylistImportPresetRepository(WaveMpDbContext dbContext) : IPlaylistImportPresetRepository
{
    public async Task<bool> AddAsync(
        PlaylistImportPreset preset,
        int maxPresetsPerUser,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.InUserTransactionAsync(
            preset.UserId,
            async token =>
            {
                // The lock of the user also serializes two presets of the same user saved at the same time.
                int count = await dbContext.PlaylistImportPresets
                    .CountAsync(stored => stored.UserId == preset.UserId, token);
                if (count >= maxPresetsPerUser)
                {
                    return false;
                }

                dbContext.PlaylistImportPresets.Add(preset);
                try
                {
                    await dbContext.SaveChangesAsync(token);
                }
                finally
                {
                    dbContext.Entry(preset).State = EntityState.Detached;
                }

                return true;
            },
            cancellationToken);
    }

    public async Task<IReadOnlyList<PlaylistImportPreset>> ListAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.PlaylistImportPresets.AsNoTracking()
            .Where(preset => preset.UserId == userId)
            .OrderBy(preset => preset.Name)
            .ThenBy(preset => preset.CreatedAt)
            .ThenBy(preset => preset.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<PlaylistImportPreset?> FindAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.PlaylistImportPresets.AsNoTracking()
            .FirstOrDefaultAsync(preset => preset.Id == id && preset.UserId == userId, cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken = default)
    {
        return await dbContext.PlaylistImportPresets
            .Where(preset => preset.Id == id && preset.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken) > 0;
    }
}
