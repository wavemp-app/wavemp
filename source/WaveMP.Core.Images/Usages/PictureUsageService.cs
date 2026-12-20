using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Images.Usages;

internal sealed class PictureUsageService(ILibraryImageRepository images) : IPictureUsageService
{
    public async Task<PictureFileUsage> GetAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<PictureFileRow> files = await images.ListPictureFilesAsync(cancellationToken);
        IReadOnlyList<PictureLinkRow> links = await images.ListPictureLinksAsync(cancellationToken);
        return Split(files, links);
    }

    /// <summary>
    /// Splits the picture files: per album, song and artist the best linked file counts (the primary one, then by
    /// path); a file counts once, with the first owner in the order album, song, artist.
    /// </summary>
    internal static PictureFileUsage Split(IReadOnlyList<PictureFileRow> files, IReadOnlyList<PictureLinkRow> links)
    {
        var byId = files.ToDictionary(file => file.MediaFileId);
        Dictionary<Guid, UsedPictureFile> used = [];
        Count(PictureUse.Album, link => link.AlbumId);
        Count(PictureUse.Song, link => link.TrackId);
        Count(PictureUse.Artist, link => link.ArtistId);

        return new PictureFileUsage(
            [.. files.Where(file => used.ContainsKey(file.MediaFileId)).Select(file => used[file.MediaFileId])],
            [.. files
                .Where(file => !used.ContainsKey(file.MediaFileId))
                .Select(file => new UnusedPictureFile(
                    file.MediaFileId,
                    file.SourceId,
                    file.RelativePath,
                    file.Size,
                    file.ModifiedAt))]);

        void Count(PictureUse use, Func<PictureLinkRow, Guid?> ownerOf)
        {
            foreach (IGrouping<Guid, PictureLinkRow> owner in links
                .Where(link => ownerOf(link) is not null && byId.ContainsKey(link.MediaFileId))
                .GroupBy(link => ownerOf(link)!.Value))
            {
                PictureFileRow best = owner
                    .Select(link => (link.IsPrimary, File: byId[link.MediaFileId]))
                    .OrderByDescending(entry => entry.IsPrimary)
                    .ThenBy(entry => entry.File.SourceId)
                    .ThenBy(entry => entry.File.RelativePath, StringComparer.Ordinal)
                    .First()
                    .File;
                used.TryAdd(
                    best.MediaFileId,
                    new UsedPictureFile(best.MediaFileId, best.SourceId, best.RelativePath, use, owner.Key));
            }
        }
    }
}
