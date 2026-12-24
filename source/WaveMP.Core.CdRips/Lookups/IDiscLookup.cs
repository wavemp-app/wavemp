using WaveMP.Core.CdRips.Metadata;
using WaveMP.Data.Entities;

namespace WaveMP.Core.CdRips.Lookups;

/// <summary>
/// The tags of a ripped disc: from the release of MusicBrainz that has its disc ID (or, if MusicBrainz does not know
/// the disc ID, a similar table of contents), with the front cover of the release from the Cover Art Archive;
/// otherwise from its CD-Text. Nothing is sent while the online lookup is switched off. Never throws for network
/// errors.
/// </summary>
public interface IDiscLookup
{
    Task<DiscLookupResult> LookUpAsync(CdRip rip, CancellationToken cancellationToken = default);
}

/// <summary>
/// The tags of a disc and where they came from.
/// </summary>
/// <param name="Status">The result of the lookup at MusicBrainz.</param>
/// <param name="Source">Where the tags came from.</param>
/// <param name="Metadata">The tags.</param>
/// <param name="Cover">The front cover of the release; <c>null</c> without.</param>
/// <param name="CoverStatus">Why there is no cover; <c>null</c> with one.</param>
public sealed record DiscLookupResult(
    CdRipLookupStatus Status,
    CdRipMetadataSource Source,
    DiscMetadata Metadata,
    byte[]? Cover,
    CdRipCoverStatus? CoverStatus);
