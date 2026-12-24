namespace WaveMP.Service.Dtos;

/// <summary>
/// The result of the lookup of a ripped CD.
/// </summary>
public sealed class CdRipLookupDto
{
    public required CdRipLookupStatusDto Status { get; init; }

    /// <summary>
    /// Where the tags of the files came from.
    /// </summary>
    public required CdRipMetadataSourceDto Source { get; init; }

    /// <summary>
    /// The MusicBrainz release the disc was found as; null without a match.
    /// </summary>
    public Guid? ReleaseId { get; init; }
}
