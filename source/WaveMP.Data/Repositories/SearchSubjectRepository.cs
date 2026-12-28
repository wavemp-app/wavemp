using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Projections;

namespace WaveMP.Data.Repositories;

internal sealed class SearchSubjectRepository(WaveMpDbContext dbContext) : ISearchSubjectRepository
{
    public Task<SearchSubjectRow?> FindTrackAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Tracks.AsNoTracking()
            .Where(track => track.Id == id)
            .Select(track => new SearchSubjectRow(track.Title, track.Artist == null ? null : track.Artist.Name))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<SearchSubjectRow?> FindAlbumAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Albums.AsNoTracking()
            .Where(album => album.Id == id)
            .Select(album => new SearchSubjectRow(
                album.Title,
                album.IsCompilation || album.AlbumArtist == null ? null : album.AlbumArtist.Name))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<SearchSubjectRow?> FindWantedTrackAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.WantedTracks.AsNoTracking()
            .Where(track => track.Id == id)
            .Select(track => new SearchSubjectRow(track.Title, track.Artist))
            .FirstOrDefaultAsync(cancellationToken);
    }
}
