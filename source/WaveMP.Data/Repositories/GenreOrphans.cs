using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Removes the genres no track has any more; rules of smart playlists that named one keep its name as text (see
/// <see cref="SmartPlaylistReferences"/>).
/// </summary>
internal static class GenreOrphans
{
    /// <summary>
    /// Removes the genres without tracks, in the transaction of the caller. Returns how many were removed.
    /// </summary>
    public static async Task<int> DeleteAsync(WaveMpDbContext dbContext, CancellationToken cancellationToken)
    {
        List<Guid> emptyGenres = await dbContext.Genres
            .Where(genre => !dbContext.Tracks.Any(track => track.GenreId == genre.Id))
            .Select(genre => genre.Id)
            .ToListAsync(cancellationToken);
        if (emptyGenres.Count == 0)
        {
            return 0;
        }

        int deleted = await dbContext.Genres
            .Where(genre => emptyGenres.Contains(genre.Id)
                && !dbContext.Tracks.Any(track => track.GenreId == genre.Id))
            .ExecuteDeleteAsync(cancellationToken);
        await SmartPlaylistReferences.RelinkAsync(
            dbContext,
            SmartPlaylistField.Genre,
            emptyGenres,
            new Dictionary<Guid, Guid>(),
            cancellationToken);
        return deleted;
    }
}
