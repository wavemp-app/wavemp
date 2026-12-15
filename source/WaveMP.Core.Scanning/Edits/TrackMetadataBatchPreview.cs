namespace WaveMP.Core.Scanning.Edits;

/// <summary>
/// One track of a selection as the metadata editor of several tracks would change it.
/// </summary>
/// <param name="TrackId">Id of the track.</param>
/// <param name="Title">Title of the track as the editor shows it.</param>
/// <param name="Status">Whether its tags can be written; only tracks that are editable change.</param>
/// <param name="TrackNumber">Number of the track after the change: its number in the order of the selection when the
/// tracks are numbered, otherwise its current number.</param>
/// <param name="ChangedFields">The fields that change in this track, in the order of
/// <see cref="TrackMetadataBatchField"/>.</param>
public sealed record TrackMetadataBatchTrack(
    Guid TrackId,
    string Title,
    TrackMetadataStatus Status,
    int? TrackNumber,
    IReadOnlyList<TrackMetadataBatchField> ChangedFields);

/// <summary>
/// How many tracks a changed field changes.
/// </summary>
/// <param name="Field">The field.</param>
/// <param name="TrackCount">Number of tracks whose value changes; tracks that have the value already, or whose tags
/// cannot be written, do not count.</param>
public sealed record TrackMetadataFieldChange(TrackMetadataBatchField Field, int TrackCount);

/// <summary>
/// A selection of tracks for the metadata editor of several tracks: the values the tracks share or that differ, and
/// what the changes would change in how many tracks.
/// </summary>
/// <param name="Tracks">The tracks that exist, in the order of the selection.</param>
/// <param name="MissingCount">Number of tracks of the selection that do not exist (any more).</param>
/// <param name="Values">The shared and different values of the tracks.</param>
/// <param name="Changes">Every changed field of the request with the number of tracks it changes.</param>
public sealed record TrackMetadataBatchPreview(
    IReadOnlyList<TrackMetadataBatchTrack> Tracks,
    int MissingCount,
    TrackMetadataSelection Values,
    IReadOnlyList<TrackMetadataFieldChange> Changes)
{
    public int EditableCount => Tracks.Count(track => track.Status == TrackMetadataStatus.Editable);

    public int NoAudioCount => Tracks.Count(track => track.Status == TrackMetadataStatus.NoAudio);

    public int NotWritableCount => Tracks.Count(track => track.Status == TrackMetadataStatus.NotWritable);

    /// <summary>
    /// Number of tracks with at least one change.
    /// </summary>
    public int ChangedTrackCount => Tracks.Count(track => track.ChangedFields.Count > 0);
}
