using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Texts;

namespace WaveMP.Data.Repositories;

internal sealed class TrackMetadataRepository(WaveMpDbContext dbContext) : ITrackMetadataRepository
{
    public async Task<TrackEditTarget?> FindEditTargetAsync(
        Guid trackId,
        CancellationToken cancellationToken = default)
    {
        var folder = await dbContext.Tracks.AsNoTracking()
            .Where(track => track.Id == trackId)
            .Select(track => new { track.SourceId, track.DirectoryPath })
            .FirstOrDefaultAsync(cancellationToken);
        if (folder is null)
        {
            return null;
        }

        MediaFile? audioFile = await dbContext.MediaFiles.AsNoTracking()
            .FirstOrDefaultAsync(
                file => file.TrackId == trackId && file.Kind == MediaFileKind.Audio && file.IsPrimary,
                cancellationToken);
        return new TrackEditTarget(trackId, folder.SourceId, folder.DirectoryPath, audioFile);
    }

    public async Task AddTagBackupAsync(TagBackup backup, CancellationToken cancellationToken = default)
    {
        dbContext.TagBackups.Add(backup);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            dbContext.Entry(backup).State = EntityState.Detached;
        }
    }

    public Task SetWritableAsync(Guid mediaFileId, bool isWritable, CancellationToken cancellationToken = default)
    {
        return dbContext.MediaFiles
            .Where(file => file.Id == mediaFileId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(file => file.IsWritable, isWritable), cancellationToken);
    }

    public Task<int> RenameArtistAsync(
        string normalizedName,
        string name,
        CancellationToken cancellationToken = default)
    {
        string searchKey = SearchKeys.Of(name) ?? string.Empty;
        return dbContext.Artists
            .Where(artist => artist.NormalizedName == normalizedName && artist.Name != name)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(artist => artist.Name, name)
                    .SetProperty(artist => artist.SearchKey, searchKey),
                cancellationToken);
    }

    public Task<int> RenameGenreAsync(
        string normalizedName,
        string name,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Genres
            .Where(genre => genre.NormalizedName == normalizedName && genre.Name != name)
            .ExecuteUpdateAsync(setters => setters.SetProperty(genre => genre.Name, name), cancellationToken);
    }

    public Task<int> RenameMoodAsync(
        string normalizedName,
        string name,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Moods
            .Where(mood => mood.NormalizedName == normalizedName && mood.Name != name)
            .ExecuteUpdateAsync(setters => setters.SetProperty(mood => mood.Name, name), cancellationToken);
    }
}
