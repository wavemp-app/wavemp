namespace WaveMP.Data.Entities;

/// <summary>
/// An answer of an online service that the lookup of genres keeps, so tracks of the same album or artist and later
/// runs do not ask the service again: the genres of a release group or an artist at MusicBrainz, the top tags of an
/// artist at Last.fm, or the list of all genres of MusicBrainz. Kept until it is older than the cache duration of the
/// lookup; it survives a restart.
/// </summary>
public class OnlineGenreCacheEntry
{
    /// <summary>
    /// Longest key: a prefix and a normalized name of an artist.
    /// </summary>
    public const int KeyMaxLength = 512;

    /// <summary>
    /// What the answer is about, e.g. <c>musicbrainz:artist:{id}</c>; never shown.
    /// </summary>
    public required string Key { get; set; }

    /// <summary>
    /// The names of the answer in their order, the best first; empty if the service knows none.
    /// </summary>
    public List<string> Names { get; set; } = [];

    /// <summary>
    /// When the service answered.
    /// </summary>
    public required DateTimeOffset FetchedAt { get; set; }
}
