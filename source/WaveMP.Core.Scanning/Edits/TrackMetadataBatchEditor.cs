using Microsoft.Extensions.Logging;
using WaveMP.Core.Metadata.Tags;

namespace WaveMP.Core.Scanning.Edits;

/// <summary>
/// Edits several tracks through the metadata editor of one track (<see cref="ITrackMetadataEditor"/>), so each track
/// is checked, backed up, written and read again exactly as in the editor of one track. The changes are normalized
/// once and compared with each track (see <see cref="TrackMetadataBatchPlans"/>); a track that has every value
/// already is not written at all.
/// </summary>
internal sealed class TrackMetadataBatchEditor(
    ITrackMetadataEditor editor,
    ILogger<TrackMetadataBatchEditor> logger) : ITrackMetadataBatchEditor
{
    public async Task<TrackMetadataBatchPreview> PreviewAsync(
        TrackMetadataBatchRequest request,
        CancellationToken cancellationToken = default)
    {
        TagChanges changes = NormalizedChanges(request);
        IReadOnlyList<Guid> ids = request.DistinctTrackIds;
        List<TrackMetadata> found = [];
        List<TrackMetadataBatchTrack> tracks = [];
        foreach (Guid id in ids)
        {
            if (await editor.GetAsync(id, cancellationToken) is not { } metadata)
            {
                continue;
            }

            found.Add(metadata);
            int? number = request.NumberInSelectionOrder ? found.Count : null;
            TagChanges plan = metadata.Status == TrackMetadataStatus.Editable
                ? TrackMetadataBatchPlans.PlanFor(metadata, changes, number)
                : TagChanges.None;
            tracks.Add(new TrackMetadataBatchTrack(
                metadata.TrackId,
                metadata.Title,
                metadata.Status,
                number ?? metadata.TrackNumber,
                TrackMetadataBatchPlans.ChangedFields(plan, request.SetCover)));
        }

        IReadOnlyList<TrackMetadataFieldChange> counts = [.. TrackMetadataBatchPlans
            .Requested(changes, request.NumberInSelectionOrder, request.SetCover)
            .Select(field => new TrackMetadataFieldChange(
                field,
                tracks.Count(track => track.ChangedFields.Contains(field))))];
        return new TrackMetadataBatchPreview(
            tracks,
            ids.Count - found.Count,
            TrackMetadataBatchPlans.Share(found),
            counts);
    }

    public async Task<TrackMetadataBatchResult> UpdateAsync(
        TrackMetadataBatchRequest request,
        CancellationToken cancellationToken = default)
    {
        TagChanges changes = NormalizedChanges(request);
        List<TrackMetadataBatchItem> items = [];
        int position = 0;
        foreach (Guid id in request.DistinctTrackIds)
        {
            if (await editor.GetAsync(id, cancellationToken) is not { } metadata)
            {
                items.Add(new TrackMetadataBatchItem(id, TrackMetadataBatchOutcome.NotFound, []));
                continue;
            }

            position++;
            items.Add(await UpdateAsync(
                metadata,
                changes,
                request.NumberInSelectionOrder ? position : null,
                cancellationToken));
        }

        var result = new TrackMetadataBatchResult(items);
        logger.LogInformation(
            "Metadata of {Count} tracks changed at once: {Written} written, {Unchanged} unchanged, {Skipped} skipped",
            items.Count,
            result.WrittenCount,
            result.UnchangedCount,
            result.SkippedCount);
        return result;
    }

    private async Task<TrackMetadataBatchItem> UpdateAsync(
        TrackMetadata metadata,
        TagChanges changes,
        int? number,
        CancellationToken cancellationToken)
    {
        if (metadata.Status != TrackMetadataStatus.Editable)
        {
            return new TrackMetadataBatchItem(metadata.TrackId, Outcome(metadata.Status), []);
        }

        TagChanges plan = TrackMetadataBatchPlans.PlanFor(metadata, changes, number);
        if (plan.IsEmpty)
        {
            return new TrackMetadataBatchItem(metadata.TrackId, TrackMetadataBatchOutcome.Unchanged, []);
        }

        TrackMetadataResult written = await editor.UpdateAsync(metadata.TrackId, plan, cancellationToken);
        return written.Error switch
        {
            null => new TrackMetadataBatchItem(
                metadata.TrackId,
                TrackMetadataBatchOutcome.Written,
                TrackMetadataBatchPlans.ChangedFields(plan)),
            TrackMetadataError.NoAudio =>
                new TrackMetadataBatchItem(metadata.TrackId, TrackMetadataBatchOutcome.NoAudio, []),
            TrackMetadataError.NotWritable =>
                new TrackMetadataBatchItem(metadata.TrackId, TrackMetadataBatchOutcome.NotWritable, []),
            _ => new TrackMetadataBatchItem(metadata.TrackId, TrackMetadataBatchOutcome.NotFound, []),
        };
    }

    private static TagChanges NormalizedChanges(TrackMetadataBatchRequest request)
    {
        return TrackMetadataEditor.Normalize(TrackMetadataBatchPlans.Restrict(request.Changes));
    }

    private static TrackMetadataBatchOutcome Outcome(TrackMetadataStatus status)
    {
        return status == TrackMetadataStatus.NoAudio
            ? TrackMetadataBatchOutcome.NoAudio
            : TrackMetadataBatchOutcome.NotWritable;
    }
}
