namespace WaveMP.Data.Entities;

/// <summary>
/// The result of the lookup of the metadata of an imported song in the online services. Stored as its name.
/// </summary>
public enum ImportLookupStatus
{
    /// <summary>
    /// The services know the song (see <see cref="ImportItem.LookupScore"/>).
    /// </summary>
    Matched,

    /// <summary>
    /// The services found nothing that fits.
    /// </summary>
    NoMatch,

    /// <summary>
    /// Nothing was looked up: the online lookup is switched off.
    /// </summary>
    Skipped,

    /// <summary>
    /// The services could not be reached; the song can be looked up later from the review.
    /// </summary>
    Failed,
}
