namespace WaveMP.Data.Entities;

/// <summary>
/// What happened to the front cover of the release of a ripped CD. Stored as its name.
/// </summary>
public enum CdRipCoverStatus
{
    /// <summary>
    /// The front cover is the picture of the album now.
    /// </summary>
    Saved,

    /// <summary>
    /// The album already had a picture; it stays.
    /// </summary>
    AlbumHasCover,

    /// <summary>
    /// The release has no front cover in the Cover Art Archive.
    /// </summary>
    NotFound,

    /// <summary>
    /// Nothing to do: the disc was not found at MusicBrainz, or no track became part of an album.
    /// </summary>
    Skipped,

    /// <summary>
    /// The cover could not be fetched or written.
    /// </summary>
    Failed,
}
