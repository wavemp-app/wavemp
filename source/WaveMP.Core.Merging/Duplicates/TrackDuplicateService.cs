using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Library.Options;
using WaveMP.Core.Merging.Merges;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Merging.Duplicates;

internal sealed class TrackDuplicateService(
    ITrackDuplicateRepository repository,
    IOptions<LibraryCheckOptions> checkOptions,
    TimeProvider timeProvider,
    ILogger<TrackDuplicateService> logger) : ITrackDuplicateService
{
    public async Task<Page<TrackDuplicate>?> ListDuplicatesAsync(
        Guid trackId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        if (await repository.FindAsync(trackId, cancellationToken) is not { } song)
        {
            return null;
        }

        Page<TrackDuplicateRow> page = await repository.ListDuplicatesAsync(
            trackId,
            checkOptions.Value.DuplicateDurationTolerance,
            offset,
            limit,
            cancellationToken);
        return new Page<TrackDuplicate>(
            [.. page.Items.Select(other => new TrackDuplicate(other, KindOf(song, other)))],
            page.Offset,
            page.Limit,
            page.Total);
    }

    public async Task<Page<TrackDuplicateRow>?> ListDistinctionsAsync(
        Guid trackId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return await repository.FindAsync(trackId, cancellationToken) is null
            ? null
            : await repository.ListDistinctionsAsync(trackId, offset, limit, cancellationToken);
    }

    public async Task<TrackDistinctionStatus> MarkDistinctAsync(
        Guid trackId,
        Guid otherTrackId,
        CancellationToken cancellationToken = default)
    {
        if (trackId == otherTrackId)
        {
            return TrackDistinctionStatus.SameTrack;
        }

        if (await repository.FindAsync(trackId, cancellationToken) is null
            || await repository.FindAsync(otherTrackId, cancellationToken) is null)
        {
            return TrackDistinctionStatus.TrackNotFound;
        }

        if (await repository.AddDistinctionAsync(
                trackId,
                otherTrackId,
                TrackDistinctionOrigin.Dismissed,
                timeProvider.GetUtcNow(),
                cancellationToken))
        {
            logger.LogInformation(
                "The songs {TrackId} and {OtherTrackId} are not the same song",
                trackId,
                otherTrackId);
        }

        return TrackDistinctionStatus.Done;
    }

    public async Task<TrackDistinctionStatus> UnmarkDistinctAsync(
        Guid trackId,
        Guid otherTrackId,
        CancellationToken cancellationToken = default)
    {
        if (await repository.FindAsync(trackId, cancellationToken) is null)
        {
            return TrackDistinctionStatus.TrackNotFound;
        }

        if (!await repository.RemoveDistinctionAsync(trackId, otherTrackId, cancellationToken))
        {
            return TrackDistinctionStatus.NotMarked;
        }

        logger.LogInformation(
            "The songs {TrackId} and {OtherTrackId} may be suggested as duplicates again",
            trackId,
            otherTrackId);
        return TrackDistinctionStatus.Done;
    }

    /// <summary>
    /// Audio and video: one song has only the audio file, the other one only the video. Everything else brings files of
    /// the same kind together.
    /// </summary>
    internal static TrackMergeKind KindOf(TrackDuplicateRow song, TrackDuplicateRow other)
    {
        bool audioAndVideo =
            (song is { HasAudio: true, HasVideo: false } && other is { HasAudio: false, HasVideo: true })
            || (song is { HasAudio: false, HasVideo: true } && other is { HasAudio: true, HasVideo: false });
        return audioAndVideo ? TrackMergeKind.AudioAndVideo : TrackMergeKind.SameKind;
    }
}
