using Microsoft.Extensions.Logging;
using WaveMP.Core.CdRips.Discs;
using WaveMP.Core.CdRips.Metadata;
using WaveMP.Core.OnlineMetadata.Clients;
using WaveMP.Core.OnlineMetadata.Covers;
using WaveMP.Core.OnlineMetadata.Updates;
using WaveMP.Data.Entities;

namespace WaveMP.Core.CdRips.Lookups;

internal sealed class DiscLookup(
    IMusicBrainzClient musicBrainz,
    IReleaseCoverDownloader covers,
    ILogger<DiscLookup> logger) : IDiscLookup
{
    public async Task<DiscLookupResult> LookUpAsync(CdRip rip, CancellationToken cancellationToken = default)
    {
        DiscToc toc = TocOf(rip);
        OnlineResponse<IReadOnlyList<MusicBrainzDiscRelease>> response =
            await musicBrainz.LookUpDiscAsync(rip.DiscId, toc.LookupText(), cancellationToken);
        DiscChoice? choice = response.IsFound
            ? DiscReleaseChooser.Choose(response.Value, rip.DiscId, [.. rip.Tracks.Select(track => track.Number)])
            : null;
        CdRipLookupStatus status = response.Status switch
        {
            OnlineStatus.Found when choice is not null => CdRipLookupStatus.Matched,
            OnlineStatus.Found => CdRipLookupStatus.NoMatch,
            OnlineStatus.Disabled => CdRipLookupStatus.Skipped,
            _ => CdRipLookupStatus.Failed,
        };
        logger.LogInformation(
            "Disc {DiscId} of rip {RipId}: lookup {Status}, release {ReleaseId}",
            rip.DiscId,
            rip.Id,
            status,
            choice?.Release.Id);

        if (choice is null)
        {
            return CdTextMetadata.HasText(rip)
                ? new DiscLookupResult(
                    status,
                    CdRipMetadataSource.CdText,
                    CdTextMetadata.Of(rip),
                    null,
                    CdRipCoverStatus.Skipped)
                : new DiscLookupResult(
                    status,
                    CdRipMetadataSource.None,
                    DiscMetadata.Empty,
                    null,
                    CdRipCoverStatus.Skipped);
        }

        if (choice.Release.CoverArtArchive is { Front: false })
        {
            return new DiscLookupResult(
                status,
                CdRipMetadataSource.MusicBrainz,
                choice.Metadata,
                null,
                CdRipCoverStatus.NotFound);
        }

        ReleaseCoverDownload cover = await covers.DownloadAsync(choice.Release.Id, cancellationToken);
        CdRipCoverStatus? coverStatus = cover switch
        {
            { Picture: not null } => null,
            { Error: OnlineApplyError.CoverNotFound } => CdRipCoverStatus.NotFound,
            _ => CdRipCoverStatus.Failed,
        };
        return new DiscLookupResult(
            status,
            CdRipMetadataSource.MusicBrainz,
            choice.Metadata,
            cover.Picture,
            coverStatus);
    }

    /// <summary>
    /// The table of contents of a rip.
    /// </summary>
    internal static DiscToc TocOf(CdRip rip)
    {
        return new DiscToc(rip.FirstTrack, rip.LeadOutOffset, [.. rip.Tracks.Select(track => track.Offset)]);
    }
}
