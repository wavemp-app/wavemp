using WaveMP.Core.Library.Searches;
using WaveMP.Core.Metadata.Texts;

namespace WaveMP.Service.Queries;

/// <summary>
/// Limits of the query parameters and the metadata of the library.
/// </summary>
public static class LibraryLimits
{
    /// <summary>
    /// Longest search text (<c>q</c>).
    /// </summary>
    public const int TextMaxLength = SearchText.MaxLength;

    /// <summary>
    /// Longest title or name (track, artist, album), as long as a stored one.
    /// </summary>
    public const int NameMaxLength = MetadataText.MaxLength;

    /// <summary>
    /// Longest genre of the filter, as long as a stored genre.
    /// </summary>
    public const int GenreMaxLength = 128;

    /// <summary>
    /// Longest mood of the filter, as long as a stored mood.
    /// </summary>
    public const int MoodMaxLength = 128;

    public const int MinYear = 1;

    public const int MaxYear = 9999;

    /// <summary>
    /// Highest track or disc number.
    /// </summary>
    public const int MaxNumber = 9999;

    /// <summary>
    /// Most artists or album artists the metadata editor writes for one song or album.
    /// </summary>
    public const int MaxArtists = 50;
}
