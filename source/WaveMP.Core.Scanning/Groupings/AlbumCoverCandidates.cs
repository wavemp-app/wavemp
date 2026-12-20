using WaveMP.Core.Metadata.Paths;
using WaveMP.Core.Scanning.Qualities;
using WaveMP.Data.Repositories;
using WaveMP.Data.Texts;

namespace WaveMP.Core.Scanning.Groupings;

/// <summary>
/// Finds the covers of albums: pictures with the given cover names (the scan passes the fixed name of
/// <see cref="PictureNames"/>, <c>cover.jpg</c>) in the folders of the album's tracks (in their media source), and
/// for disc folders such as <c>CD1</c> also in the folder above. A picture named after the album
/// (<c>Title.album.jpg</c>, see <see cref="AlbumCoverImage.AlbumNameSuffix"/>) in these folders belongs to the album
/// whose title has the same key (<see cref="NameKeys"/>) and comes before the pictures with a cover name: WaveMP
/// writes it in a folder shared with other albums. The best one comes first: by the order of the cover names, then by
/// quality.
/// </summary>
public static class AlbumCoverCandidates
{
    public static IReadOnlyDictionary<Guid, IReadOnlyList<AlbumCoverImage>> Select(
        IReadOnlyList<AlbumFolder> albumFolders,
        IReadOnlyList<AlbumCoverImage> images,
        IReadOnlyList<string> coverNames)
    {
        var priority = coverNames
            .Select((name, index) => (Key: FileGrouper.NormalizeBaseName(name), Index: index))
            .DistinctBy(entry => entry.Key)
            .ToDictionary(entry => entry.Key, entry => entry.Index, StringComparer.Ordinal);
        ILookup<(Guid SourceId, string DirectoryPath), AlbumCoverImage> imagesByDirectory = images
            .Where(image => priority.ContainsKey(image.NormalizedBaseName))
            .ToLookup(image => (image.SourceId, image.DirectoryPath));
        ILookup<(Guid SourceId, string DirectoryPath), (AlbumCoverImage Image, string Key)> namedByDirectory = images
            .Select(image => (Image: image, Key: AlbumKeyOf(image.NormalizedBaseName)))
            .Where(named => named.Key is not null)
            .ToLookup(named => (named.Image.SourceId, named.Image.DirectoryPath), named => (named.Image, named.Key!));

        Dictionary<Guid, IReadOnlyList<AlbumCoverImage>> covers = [];
        foreach (IGrouping<Guid, AlbumFolder> album in albumFolders.GroupBy(folder => folder.AlbumId))
        {
            HashSet<(Guid SourceId, string DirectoryPath)> directories = [];
            foreach (AlbumFolder folder in album)
            {
                directories.Add((folder.SourceId, folder.DirectoryPath));
                if (ParentOfDiscFolder(folder.DirectoryPath) is { } parent)
                {
                    directories.Add((folder.SourceId, parent));
                }
            }

            string? titleKey = NameKeys.Of(
                album.Select(folder => folder.AlbumTitle).FirstOrDefault(title => title is not null));
            List<AlbumCoverImage> named = titleKey is null
                ? []
                : [.. directories
                    .SelectMany(directory => namedByDirectory[directory])
                    .Where(candidate => candidate.Key == titleKey)
                    .Select(candidate => candidate.Image)];
            named.Sort(CompareQuality);
            List<AlbumCoverImage> candidates = [.. directories.SelectMany(directory => imagesByDirectory[directory])];
            candidates.Sort((x, y) =>
            {
                int result = priority[x.NormalizedBaseName].CompareTo(priority[y.NormalizedBaseName]);
                return result != 0 ? result : CompareQuality(x, y);
            });
            candidates.InsertRange(0, named);

            if (candidates.Count > 0)
            {
                covers[album.Key] = candidates;
            }
        }

        return covers;
    }

    /// <summary>
    /// The key of the album a picture is named after (<c>Title.album</c>), or <c>null</c> for other pictures.
    /// </summary>
    public static string? AlbumKeyOf(string normalizedBaseName)
    {
        return normalizedBaseName.Length > AlbumCoverImage.AlbumNameSuffix.Length
            && normalizedBaseName.EndsWith(AlbumCoverImage.AlbumNameSuffix, StringComparison.Ordinal)
                ? NameKeys.Of(normalizedBaseName[..^AlbumCoverImage.AlbumNameSuffix.Length])
                : null;
    }

    private static int CompareQuality(AlbumCoverImage x, AlbumCoverImage y)
    {
        return ImageQuality.Compare(
            (true, x.Width, x.Height, x.Size, x.RelativePath),
            (true, y.Width, y.Height, y.Size, y.RelativePath));
    }

    /// <summary>
    /// The folder above a disc folder such as <c>Album/CD1</c>, otherwise <c>null</c>.
    /// </summary>
    public static string? ParentOfDiscFolder(string directoryPath)
    {
        int slash = directoryPath.LastIndexOf('/');
        string name = slash < 0 ? directoryPath : directoryPath[(slash + 1)..];
        return DiscFolders.TryParse(name, out _) ? (slash < 0 ? string.Empty : directoryPath[..slash]) : null;
    }
}
