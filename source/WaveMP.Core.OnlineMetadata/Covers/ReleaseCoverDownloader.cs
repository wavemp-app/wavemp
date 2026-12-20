using WaveMP.Core.Library.Covers;
using WaveMP.Core.OnlineMetadata.Clients;
using WaveMP.Core.OnlineMetadata.Updates;

namespace WaveMP.Core.OnlineMetadata.Covers;

/// <summary>
/// The front cover of a release, or why it cannot be applied.
/// </summary>
/// <param name="Picture">The picture; <c>null</c> with an error.</param>
/// <param name="Error">Why there is no picture.</param>
/// <param name="RetryAfter">How long the Cover Art Archive still limits the requests, with a limit.</param>
public sealed record ReleaseCoverDownload(byte[]? Picture, OnlineApplyError? Error, TimeSpan? RetryAfter = null);

/// <summary>
/// Downloads the front cover of a release from the Cover Art Archive to apply it.
/// </summary>
public interface IReleaseCoverDownloader
{
    /// <summary>
    /// The front cover of the release (1200 pixels, or 500 if the release has no larger one).
    /// </summary>
    Task<ReleaseCoverDownload> DownloadAsync(Guid releaseId, CancellationToken cancellationToken = default);
}

internal sealed class ReleaseCoverDownloader(ICoverArtArchiveClient coverArtArchive) : IReleaseCoverDownloader
{
    public async Task<ReleaseCoverDownload> DownloadAsync(
        Guid releaseId,
        CancellationToken cancellationToken = default)
    {
        OnlineResponse<byte[]> response =
            await coverArtArchive.GetFrontCoverAsync(releaseId, CoverArtSize.ExtraLarge, cancellationToken);
        if (response.Status == OnlineStatus.NotFound)
        {
            response = await coverArtArchive.GetFrontCoverAsync(releaseId, CoverArtSize.Large, cancellationToken);
        }

        return response.Status switch
        {
            OnlineStatus.Found when response.IsFound && ImageFormats.Detect(response.Value) is not null =>
                new ReleaseCoverDownload(response.Value, null),
            OnlineStatus.NotFound => new ReleaseCoverDownload(null, OnlineApplyError.CoverNotFound),
            OnlineStatus.Disabled => new ReleaseCoverDownload(null, OnlineApplyError.Disabled),
            OnlineStatus.RateLimited =>
                new ReleaseCoverDownload(null, OnlineApplyError.RateLimited, response.RetryAfter),
            _ => new ReleaseCoverDownload(null, OnlineApplyError.Unavailable),
        };
    }
}
