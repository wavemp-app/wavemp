namespace WaveMP.Service.Dtos;

/// <summary>
/// A selection of tracks for the metadata editor of several tracks: the values the tracks share or that differ, and
/// what the changes would change in how many tracks. Nothing is written.
/// </summary>
public sealed class TrackMetadataBatchPreviewDto
{
    /// <summary>
    /// Number of tracks of the selection that exist.
    /// </summary>
    public required int TrackCount { get; init; }

    /// <summary>
    /// Number of tracks whose tags can be written.
    /// </summary>
    public required int EditableCount { get; init; }

    /// <summary>
    /// Number of tracks with a video only; their tags are never written.
    /// </summary>
    public required int NoAudioCount { get; init; }

    /// <summary>
    /// Number of tracks whose audio file cannot be written.
    /// </summary>
    public required int NotWritableCount { get; init; }

    /// <summary>
    /// Number of tracks of the selection that do not exist (any more).
    /// </summary>
    public required int MissingCount { get; init; }

    /// <summary>
    /// Number of tracks with at least one change.
    /// </summary>
    public required int ChangedTrackCount { get; init; }

    /// <summary>
    /// The shared and different values of the tracks.
    /// </summary>
    public required TrackMetadataSelectionDto Values { get; init; }

    /// <summary>
    /// Every changed field of the request with the number of tracks it changes, in a fixed order (artists, album,
    /// album artists, year, track number, disc number, genre, mood, cover).
    /// </summary>
    public required IReadOnlyList<TrackMetadataFieldChangeDto> Changes { get; init; }

    /// <summary>
    /// The tracks that exist, in the order of the selection.
    /// </summary>
    public required IReadOnlyList<TrackMetadataBatchTrackDto> Tracks { get; init; }
}
