using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;

namespace WaveMP.Data.Repositories;

internal sealed class LibraryImageRepository(WaveMpDbContext dbContext) : ILibraryImageRepository
{
    public async Task<AlbumImageFoldersRow?> GetAlbumFoldersAsync(
        Guid albumId,
        CancellationToken cancellationToken = default)
    {
        string? title = await dbContext.Albums.AsNoTracking()
            .Where(album => album.Id == albumId)
            .Select(album => album.Title)
            .FirstOrDefaultAsync(cancellationToken);
        if (title is null)
        {
            return null;
        }

        List<LibraryImageFolderRow> folders = await dbContext.Tracks.AsNoTracking()
            .Where(track => track.AlbumId == albumId)
            .GroupBy(track => new { track.SourceId, track.DirectoryPath })
            .Select(group => new LibraryImageFolderRow(group.Key.SourceId, group.Key.DirectoryPath, group.Count()))
            .ToListAsync(cancellationToken);
        return new AlbumImageFoldersRow(albumId, title, folders);
    }

    public async Task<IReadOnlyList<AlbumFolder>> ListAlbumFoldersAtAsync(
        Guid sourceId,
        string directoryPath,
        CancellationToken cancellationToken = default)
    {
        string prefix = directoryPath.Length == 0 ? string.Empty : directoryPath + "/";
        return await dbContext.Tracks.AsNoTracking()
            .Where(track => track.SourceId == sourceId
                && track.AlbumId != null
                && (track.DirectoryPath == directoryPath || track.DirectoryPath.StartsWith(prefix)))
            .Select(track => new AlbumFolder(
                track.AlbumId!.Value,
                track.SourceId,
                track.DirectoryPath,
                track.Album!.Title))
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ArtistFolder>> GetArtistFoldersAsync(
        Guid artistId,
        CancellationToken cancellationToken = default)
    {
        List<ArtistFolder> asTrackArtist = await dbContext.TrackArtistCredits.AsNoTracking()
            .Where(credit => credit.ArtistId == artistId)
            .Select(credit => new ArtistFolder(
                credit.ArtistId,
                credit.Artist!.Name,
                credit.Track!.SourceId,
                credit.Track.DirectoryPath))
            .Distinct()
            .ToListAsync(cancellationToken);
        List<ArtistFolder> asAlbumArtist = await dbContext.Tracks.AsNoTracking()
            .Where(track => track.Album != null)
            .SelectMany(track => track.Album!.ArtistCredits
                .Where(credit => credit.ArtistId == artistId)
                .Select(credit => new ArtistFolder(
                    credit.ArtistId,
                    credit.Artist!.Name,
                    track.SourceId,
                    track.DirectoryPath)))
            .Distinct()
            .ToListAsync(cancellationToken);
        return [.. asTrackArtist.Union(asAlbumArtist)];
    }

    public async Task<IReadOnlyList<StoredCoverRow>> ListStoredCoversAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.OnlineCovers.AsNoTracking()
            .OrderBy(cover => cover.CreatedAt)
            .ThenBy(cover => cover.Id)
            .Select(cover => new StoredCoverRow(cover.Id, cover.AlbumId, cover.TrackId, cover.FileName))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> RemoveStoredCoverAsync(
        Guid id,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.OnlineCovers
            .Where(cover => cover.Id == id && cover.FileName == fileName)
            .ExecuteDeleteAsync(cancellationToken) > 0;
    }

    public async Task<IReadOnlyList<PictureFileRow>> ListPictureFilesAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.MediaFiles.AsNoTracking()
            .Where(file => file.Kind == MediaFileKind.Image)
            .OrderBy(file => file.SourceId)
            .ThenBy(file => file.RelativePath)
            .Select(file => new PictureFileRow(
                file.Id,
                file.SourceId,
                file.RelativePath,
                file.Size,
                file.ModifiedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PictureLinkRow>> ListPictureLinksAsync(
        CancellationToken cancellationToken = default)
    {
        List<PictureLinkRow> links = await dbContext.Covers.AsNoTracking()
            .Where(cover => cover.Source == CoverSource.File)
            .Select(cover => new PictureLinkRow(
                cover.MediaFileId,
                cover.AlbumId,
                cover.TrackId,
                null,
                cover.IsPrimary))
            .ToListAsync(cancellationToken);
        links.AddRange(await dbContext.Artists.AsNoTracking()
            .Where(artist => artist.LocalPictureFileId != null)
            .Select(artist => new PictureLinkRow(artist.LocalPictureFileId!.Value, null, null, artist.Id, true))
            .ToListAsync(cancellationToken));
        return links;
    }
}
