using Microsoft.EntityFrameworkCore;

namespace WaveMP.Data.Repositories;

internal sealed class TrackDeletionRepository(WaveMpDbContext dbContext) : ITrackDeletionRepository
{
    public async Task<TrackDeletionTarget?> GetAsync(Guid trackId, CancellationToken cancellationToken = default)
    {
        var track = await dbContext.Tracks.AsNoTracking()
            .Where(entry => entry.Id == trackId)
            .Select(entry => new
            {
                entry.SourceId,
                entry.DirectoryPath,
                Plays = dbContext.PlayHistory.Count(play => play.TrackId == entry.Id),
                Ratings = dbContext.TrackRatings.Count(rating => rating.TrackId == entry.Id),
                PlaylistEntries = dbContext.PlaylistEntries.Count(playlistEntry => playlistEntry.TrackId == entry.Id),
                Favorites = dbContext.Favorites.Count(favorite => favorite.TrackId == entry.Id),
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (track is null)
        {
            return null;
        }

        List<TrackDeletionFile> files = await dbContext.MediaFiles.AsNoTracking()
            .Where(file => file.TrackId == trackId)
            .OrderBy(file => file.RelativePath)
            .Select(file => new TrackDeletionFile(file.Id, file.RelativePath, file.Kind, file.Size))
            .ToListAsync(cancellationToken);
        return new TrackDeletionTarget(
            trackId,
            track.SourceId,
            track.DirectoryPath,
            files,
            track.Plays,
            track.Ratings,
            track.PlaylistEntries,
            track.Favorites);
    }

    public async Task<bool> DeleteTrackAsync(Guid trackId, CancellationToken cancellationToken = default)
    {
        // The database removes the data of the song with it and keeps its files without a song.
        return await dbContext.Tracks
            .Where(track => track.Id == trackId)
            .ExecuteDeleteAsync(cancellationToken) > 0;
    }
}
