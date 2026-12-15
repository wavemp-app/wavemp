namespace WaveMP.Core.Scanning.Edits;

/// <summary>
/// What the metadata editor of several tracks did with one track.
/// </summary>
public enum TrackMetadataBatchOutcome
{
    /// <summary>
    /// The changes were written into the audio file.
    /// </summary>
    Written,

    /// <summary>
    /// The track has all values already; its file was not touched.
    /// </summary>
    Unchanged,

    /// <summary>
    /// The track has a video only; tags are never written to videos.
    /// </summary>
    NoAudio,

    /// <summary>
    /// The audio file cannot be written.
    /// </summary>
    NotWritable,

    /// <summary>
    /// The track does not exist (any more).
    /// </summary>
    NotFound,
}

/// <summary>
/// One track of a change of several tracks.
/// </summary>
/// <param name="TrackId">Id of the track.</param>
/// <param name="Outcome">What happened to its tags.</param>
/// <param name="ChangedFields">The fields written into its file; empty unless it was written.</param>
public sealed record TrackMetadataBatchItem(
    Guid TrackId,
    TrackMetadataBatchOutcome Outcome,
    IReadOnlyList<TrackMetadataBatchField> ChangedFields);

/// <summary>
/// Result of a change of several tracks, one item per track in the order of the selection.
/// </summary>
public sealed record TrackMetadataBatchResult(IReadOnlyList<TrackMetadataBatchItem> Items)
{
    public int WrittenCount => Items.Count(item => item.Outcome == TrackMetadataBatchOutcome.Written);

    public int UnchangedCount => Items.Count(item => item.Outcome == TrackMetadataBatchOutcome.Unchanged);

    /// <summary>
    /// Tracks whose tags could not be changed: without audio file, not writable or gone.
    /// </summary>
    public int SkippedCount => Items.Count - WrittenCount - UnchangedCount;
}
