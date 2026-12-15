namespace WaveMP.Core.Scanning.Edits;

/// <summary>
/// Edits the metadata of several tracks at once, like <see cref="ITrackMetadataEditor"/> for each track: only the
/// primary audio files are written, never videos. A track gets only the changed fields whose value it does not have
/// yet; the title is never changed, the number of a track only by numbering the tracks in the order of the
/// selection.
/// </summary>
public interface ITrackMetadataBatchEditor
{
    /// <summary>
    /// The values the tracks share or that differ, and what the changes of the request would change in how many
    /// tracks. Nothing is written.
    /// </summary>
    Task<TrackMetadataBatchPreview> PreviewAsync(
        TrackMetadataBatchRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes the changes into every track that does not have them yet, one track after the other in the order of
    /// the selection. A track that cannot be written is skipped; the others are written all the same.
    /// </summary>
    Task<TrackMetadataBatchResult> UpdateAsync(
        TrackMetadataBatchRequest request,
        CancellationToken cancellationToken = default);
}
