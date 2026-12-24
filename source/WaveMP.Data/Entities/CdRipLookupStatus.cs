namespace WaveMP.Data.Entities;

/// <summary>
/// The result of the lookup of a ripped CD at MusicBrainz. Stored as its name.
/// </summary>
public enum CdRipLookupStatus
{
    /// <summary>
    /// MusicBrainz knows the disc (see <see cref="CdRip.ReleaseId"/>).
    /// </summary>
    Matched,

    /// <summary>
    /// MusicBrainz knows no release with this disc.
    /// </summary>
    NoMatch,

    /// <summary>
    /// Nothing was looked up: the online lookup is switched off.
    /// </summary>
    Skipped,

    /// <summary>
    /// MusicBrainz could not be reached or limited the requests; the songs can be looked up later from the review.
    /// </summary>
    Failed,
}
