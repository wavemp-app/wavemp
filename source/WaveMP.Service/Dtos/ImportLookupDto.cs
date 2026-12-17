namespace WaveMP.Service.Dtos;

/// <summary>
/// The result of the lookup of the metadata of an imported song in the online services. Nothing is applied; the admin
/// applies a match from the review.
/// </summary>
public sealed class ImportLookupDto
{
    public required ImportLookupStatusDto Status { get; init; }

    /// <summary>
    /// How well the best match agrees with the song, 0 to 100; with Matched only.
    /// </summary>
    public int? Score { get; init; }

    /// <summary>
    /// The MusicBrainz recording of the best match; with Matched only.
    /// </summary>
    public Guid? RecordingId { get; init; }
}
