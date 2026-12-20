using WaveMP.Core.Images.Covers;
using WaveMP.Core.OnlineMetadata.Covers;
using WaveMP.Core.OnlineMetadata.Matches;
using WaveMP.Core.OnlineMetadata.Searches;
using WaveMP.Core.OnlineMetadata.Updates;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;

namespace WaveMP.Core.OnlineMetadata.Pictures;

internal sealed class PictureSearchService(
    IOnlineMetadataSearchService search,
    IReleaseCoverDownloader downloader,
    ILibraryCoverService covers,
    ISettingsSnapshot<OnlineMetadataSettings> settings) : IPictureSearchService
{
    /// <summary>
    /// The most releases a search returns.
    /// </summary>
    internal const int MaxCandidates = 20;

    public async Task<PictureSearchResult> SearchTrackAsync(
        Guid trackId,
        CancellationToken cancellationToken = default)
    {
        TrackSearchResult result = await search.SearchTrackAsync(trackId, cancellationToken);
        return result.Status == OnlineSearchStatus.Searched
            ? new PictureSearchResult(result.Status, CandidatesOf(result.Matches))
            : new PictureSearchResult(result.Status, [], result.RetryAfter);
    }

    public async Task<PictureSearchResult> SearchAlbumAsync(
        Guid albumId,
        CancellationToken cancellationToken = default)
    {
        AlbumSearchResult result = await search.SearchAlbumAsync(albumId, cancellationToken);
        return result.Status == OnlineSearchStatus.Searched
            ? new PictureSearchResult(result.Status, CandidatesOf(result.Matches))
            : new PictureSearchResult(result.Status, [], result.RetryAfter);
    }

    public async Task<PictureApplyResult> ApplyAsync(
        LibraryCoverOwner owner,
        Guid releaseId,
        CancellationToken cancellationToken = default)
    {
        if (!settings.Current.Enabled)
        {
            return new PictureApplyResult(OnlineApplyError.Disabled, null);
        }

        ReleaseCoverDownload download = await downloader.DownloadAsync(releaseId, cancellationToken);
        if (download.Picture is not { } picture)
        {
            return new PictureApplyResult(download.Error ?? OnlineApplyError.Unavailable, null, download.RetryAfter);
        }

        // Like every picture an admin adds, the front cover is decoded and written anew without its metadata.
        LibraryCoverSaveResult saved = await covers.UploadAsync(owner, picture, releaseId, CancellationToken.None);
        return new PictureApplyResult(null, saved);
    }

    /// <summary>
    /// The releases of the matches of a song, each once with its best agreement, the best first; recordings without
    /// a release have no cover and are left out.
    /// </summary>
    internal static IReadOnlyList<PictureCandidate> CandidatesOf(IEnumerable<TrackMatch> matches)
    {
        return Distinct(matches
            .Where(match => match.Release is not null)
            .Select(match => new PictureCandidate(
                match.Release!.Id,
                match.Values.Album,
                match.Values.AlbumArtist ?? match.Values.Artist,
                match.Release.Date,
                match.Release.Country,
                match.Release.Format,
                match.Agreement)));
    }

    /// <summary>
    /// The releases of the matches of an album, each once with its best agreement, the best first.
    /// </summary>
    internal static IReadOnlyList<PictureCandidate> CandidatesOf(IEnumerable<AlbumMatch> matches)
    {
        return Distinct(matches.Select(match => new PictureCandidate(
            match.Release.Id,
            match.Values.Album,
            match.Values.AlbumArtist,
            match.Release.Date,
            match.Release.Country,
            match.Release.Format,
            match.Agreement)));
    }

    private static PictureCandidate[] Distinct(IEnumerable<PictureCandidate> candidates)
    {
        // A stable order: the matches arrive the best first, and equal agreements keep that order.
        return [.. candidates
            .Select((candidate, index) => (Candidate: candidate, Index: index))
            .OrderByDescending(entry => entry.Candidate.Agreement)
            .ThenBy(entry => entry.Index)
            .Select(entry => entry.Candidate)
            .DistinctBy(candidate => candidate.ReleaseId)
            .Take(MaxCandidates)];
    }
}
