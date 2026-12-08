namespace WaveMP.Core.Metadata.Matches;

public enum SongMatchKind
{
    /// <summary>
    /// Another song.
    /// </summary>
    None,

    /// <summary>
    /// Similar, but not certainly the same song: the admin decides.
    /// </summary>
    Possible,

    /// <summary>
    /// The same song: title and artist agree, and album and duration as far as both know them.
    /// </summary>
    Exact,
}
