namespace WaveMP.Service.Dtos;

/// <summary>
/// Result of a change of several tracks.
/// </summary>
public sealed class TrackMetadataBatchResultDto
{
    /// <summary>
    /// Number of tracks whose tags were written.
    /// </summary>
    public required int WrittenCount { get; init; }

    /// <summary>
    /// Number of tracks that had every value already; their files were not touched.
    /// </summary>
    public required int UnchangedCount { get; init; }

    /// <summary>
    /// Number of tracks whose tags could not be changed: without audio file, not writable or gone.
    /// </summary>
    public required int SkippedCount { get; init; }

    /// <summary>
    /// Number of tracks that got the new cover.
    /// </summary>
    public required int CoverCount { get; init; }

    /// <summary>
    /// Number of tracks whose cover could not be set.
    /// </summary>
    public required int CoverFailedCount { get; init; }

    /// <summary>
    /// One item per track, in the order of the selection.
    /// </summary>
    public required IReadOnlyList<TrackMetadataBatchItemDto> Tracks { get; init; }
}
