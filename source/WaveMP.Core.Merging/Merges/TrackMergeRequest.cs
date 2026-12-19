namespace WaveMP.Core.Merging.Merges;

/// <summary>
/// Songs to merge, as the admin chose them.
/// </summary>
/// <param name="TrackIds">The songs; duplicates count once.</param>
/// <param name="AudioFileId">The audio file the merged song keeps; <c>null</c> for the best one.</param>
/// <param name="VideoFileId">The video the merged song keeps; <c>null</c> for the best one.</param>
public sealed record TrackMergeRequest(
    IReadOnlyList<Guid> TrackIds,
    Guid? AudioFileId = null,
    Guid? VideoFileId = null);
