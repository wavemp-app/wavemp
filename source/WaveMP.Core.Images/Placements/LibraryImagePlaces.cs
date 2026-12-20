using System.Text;
using WaveMP.Core.Scanning.Groupings;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;
using WaveMP.Data.Texts;

namespace WaveMP.Core.Images.Placements;

/// <summary>
/// The places of the pictures of the library next to the media files, by the rules the scan reads them with:
/// <list type="bullet">
/// <item>The cover of a song has the base name of the song in its folder (<c>Song.jpg</c>).</item>
/// <item>The cover of an album lies in the folder of the album: the folder with most of its tracks (the folder above
/// disc folders such as <c>CD1</c>). If no other album has tracks there, it is the fixed cover name
/// (<c>cover.jpg</c>, see <see cref="PictureNames"/>); otherwise it is named after the album
/// (<c>Title.album.jpg</c>), so it never becomes the cover of the other albums and never collides with the cover of a
/// song of the same name. If another album of the folder has a title with the same key, there is no unambiguous
/// place.</item>
/// <item>The picture of an artist is the fixed artist picture name (<c>artist.jpg</c>) in the folder of the artist,
/// if it has exactly one (see <see cref="ArtistPictureCandidates"/>); otherwise there is no unambiguous place.</item>
/// </list>
/// </summary>
public static class LibraryImagePlaces
{
    /// <summary>
    /// Longest base name of a picture named after an album, without <c>.album</c>; longer titles are cut.
    /// </summary>
    public const int MaxTitleLength = 120;

    private const string AlbumSuffix = ".album";

    private static readonly HashSet<string> _reservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>
    /// The folder of an album: the folder with most of its tracks, disc folders counted for the folder above them;
    /// on a tie the first by source and path. <c>null</c> for an album without tracks.
    /// </summary>
    public static (Guid SourceId, string DirectoryPath)? AlbumFolderOf(IEnumerable<LibraryImageFolderRow> folders)
    {
        return folders
            .GroupBy(folder => (folder.SourceId, DirectoryPath: AlbumDirectoryOf(folder.DirectoryPath)))
            .Select(group => (group.Key, Count: group.Sum(folder => folder.TrackCount)))
            .OrderByDescending(entry => entry.Count)
            .ThenBy(entry => entry.Key.SourceId)
            .ThenBy(entry => entry.Key.DirectoryPath, StringComparer.Ordinal)
            .Select(entry => ((Guid, string)?)entry.Key)
            .FirstOrDefault();
    }

    /// <summary>
    /// The base names an album cover may have in the folder of the album, the preferred first: in a folder of its own
    /// the cover name and then the name after the album (for a folder whose cover name is taken), in a folder shared
    /// with other albums only the name after the album; empty if there is no unambiguous name.
    /// </summary>
    /// <param name="albumId">Id of the album.</param>
    /// <param name="title">Title of the album.</param>
    /// <param name="folder">The folder of the album (see <see cref="AlbumFolderOf"/>).</param>
    /// <param name="albumsAtFolder">The albums with tracks in the folder or below it.</param>
    /// <param name="coverName">The fixed cover name (see <see cref="PictureNames.AlbumCover"/>).</param>
    public static IReadOnlyList<string> AlbumCoverNamesOf(
        Guid albumId,
        string title,
        (Guid SourceId, string DirectoryPath) folder,
        IEnumerable<AlbumFolder> albumsAtFolder,
        string coverName)
    {
        AlbumFolder[] others = [.. albumsAtFolder.Where(other =>
            other.AlbumId != albumId
            && other.SourceId == folder.SourceId
            && AlbumDirectoryOf(other.DirectoryPath) == folder.DirectoryPath)];
        string? key = NameKeys.Of(title);
        string? named = AlbumFileNameOf(title);
        bool namedIsUnique = key is not null && named is not null
            && others.All(other => NameKeys.Of(other.AlbumTitle) != key);
        if (others.Length == 0)
        {
            return namedIsUnique ? [coverName, named!] : [coverName];
        }

        return namedIsUnique ? [named!] : [];
    }

    /// <summary>
    /// The base name of a picture named after an album (<c>Title.album</c>): characters that no file system allows are
    /// replaced, spaces and dots at the ends removed and long titles cut. <c>null</c> if nothing is left.
    /// </summary>
    public static string? AlbumFileNameOf(string title)
    {
        StringBuilder name = new(title.Length);
        foreach (char character in title.Normalize(NormalizationForm.FormC))
        {
            name.Append(char.IsControl(character) || "<>:\"/\\|?*".Contains(character) ? '_' : character);
        }

        string text = name.ToString().Trim().Trim('.').Trim();
        if (text.Length > MaxTitleLength)
        {
            text = text[..MaxTitleLength].TrimEnd().TrimEnd('.');
        }

        if (!text.Any(char.IsLetterOrDigit))
        {
            return null;
        }

        return (_reservedNames.Contains(text) ? text + "_" : text) + AlbumSuffix;
    }

    /// <summary>
    /// The folder of an artist if it has exactly one, otherwise <c>null</c>.
    /// </summary>
    public static (Guid SourceId, string DirectoryPath)? ArtistFolderOf(IEnumerable<ArtistFolder> folders)
    {
        IReadOnlySet<(Guid SourceId, string DirectoryPath)> found = ArtistPictureCandidates.FoldersOf(folders);
        return found.Count == 1 ? found.First() : null;
    }

    private static string AlbumDirectoryOf(string directoryPath)
    {
        return AlbumCoverCandidates.ParentOfDiscFolder(directoryPath) ?? directoryPath;
    }
}
