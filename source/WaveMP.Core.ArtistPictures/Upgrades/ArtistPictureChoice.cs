using WaveMP.Core.Scanning.Groupings;
using WaveMP.Data.Projections;

namespace WaveMP.Core.ArtistPictures.Upgrades;

/// <summary>
/// Which picture of an artist becomes its one picture file (<c>artist.jpg</c>) on the upgrade to the fixed names of
/// the pictures.
/// </summary>
public enum ArtistPictureUpgradeSource
{
    /// <summary>
    /// Nothing to do: the artist has a picture file with the fixed name, an uploaded picture (moved into its folder on
    /// every start where possible) or no picture at all.
    /// </summary>
    None,

    /// <summary>
    /// The picture file in its folder with a name of earlier versions (e.g. <c>folder.jpg</c>).
    /// </summary>
    Local,

    /// <summary>
    /// The picture taken over from the online lookup, kept in the data folder.
    /// </summary>
    Online,
}

/// <summary>
/// Chooses the picture an artist gets as its one picture file: the picture the earlier rules showed, unless it has the
/// fixed name already. An uploaded picture is left to the move of uploaded pictures; the covers of its albums never
/// become the picture of an artist.
/// </summary>
public static class ArtistPictureChoice
{
    private static readonly string _artistKey = FileGrouper.NormalizeBaseName(PictureNames.ArtistPicture);

    public static ArtistPictureUpgradeSource Choose(ArtistPictureSources sources)
    {
        if (sources.LocalFile is { } local)
        {
            return HasFixedName(local.RelativePath)
                ? ArtistPictureUpgradeSource.None
                : ArtistPictureUpgradeSource.Local;
        }

        return sources switch
        {
            { Uploaded: not null } => ArtistPictureUpgradeSource.None,
            { Online: not null } => ArtistPictureUpgradeSource.Online,
            _ => ArtistPictureUpgradeSource.None,
        };
    }

    /// <summary>
    /// Whether a picture file of an artist has the fixed name <c>artist</c>.
    /// </summary>
    public static bool HasFixedName(string relativePath)
    {
        int slash = relativePath.LastIndexOf('/');
        string fileName = relativePath[(slash + 1)..];
        int dot = fileName.LastIndexOf('.');
        string baseName = dot > 0 ? fileName[..dot] : fileName;
        return FileGrouper.NormalizeBaseName(baseName) == _artistKey;
    }
}
