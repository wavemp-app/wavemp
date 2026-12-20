using WaveMP.Core.Scanning.Groupings;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;

namespace WaveMP.Core.Images.Upgrades;

/// <summary>
/// Chooses the picture an album gets as its one picture file on the upgrade to the fixed names, from the covers the
/// scan of the earlier version found: none if the album has a picture with a fixed name (<c>cover.jpg</c> or
/// <c>Title.album.jpg</c>) or a picture in the data folder; otherwise the picture the earlier rules showed (its best
/// picture file of any earlier cover name, e.g. <c>folder.jpg</c>); otherwise a picture embedded in one of its songs,
/// in the order of the discs and tracks. The picture of an artist never becomes the picture of an album.
/// </summary>
public static class AlbumPictureChoice
{
    private static readonly string _coverKey = FileGrouper.NormalizeBaseName(PictureNames.AlbumCover);

    /// <param name="albumId">The album.</param>
    /// <param name="candidates">The covers of the album and of its songs.</param>
    public static CoverCandidateRow? Choose(Guid albumId, IEnumerable<CoverCandidateRow> candidates)
    {
        CoverCandidateRow[] rows = [.. candidates];
        if (rows.Any(row => row.AlbumId == albumId && row.Source == CoverSource.Online))
        {
            return null;
        }

        CoverCandidateRow[] files = [.. rows.Where(row => row.AlbumId == albumId && row.Source == CoverSource.File)];
        if (files.Any(file => HasFixedName(file.RelativePath)))
        {
            return null;
        }

        return files
                .OrderByDescending(file => file.IsPrimary)
                .ThenBy(file => file.RelativePath, StringComparer.Ordinal)
                .FirstOrDefault()
            ?? rows
                .Where(row => row.TrackAlbumId == albumId && row.Source == CoverSource.Embedded)
                .OrderBy(row => row.DiscNumber ?? int.MaxValue)
                .ThenBy(row => row.TrackNumber ?? int.MaxValue)
                .ThenBy(row => row.TrackTitle, StringComparer.Ordinal)
                .ThenBy(row => row.CoverId)
                .FirstOrDefault();
    }

    /// <summary>
    /// Whether a picture file of an album has a fixed name: <c>cover</c> or the name after an album
    /// (<c>Title.album</c>; the scan links it only to the album of that title).
    /// </summary>
    public static bool HasFixedName(string relativePath)
    {
        int slash = relativePath.LastIndexOf('/');
        string fileName = relativePath[(slash + 1)..];
        int dot = fileName.LastIndexOf('.');
        string baseName = dot > 0 ? fileName[..dot] : fileName;
        string key = FileGrouper.NormalizeBaseName(baseName);
        return key == _coverKey || AlbumCoverCandidates.AlbumKeyOf(key) is not null;
    }
}
