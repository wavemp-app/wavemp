namespace WaveMP.Core.Merging.Merges;

/// <summary>
/// The outcome of a merge or its preview, with what it does (or did) when it is <see cref="TrackMergeStatus.Done"/>.
/// </summary>
public sealed record TrackMergeResult(TrackMergeStatus Status, TrackMergePreview? Preview)
{
    public static TrackMergeResult Failure(TrackMergeStatus status)
    {
        return new TrackMergeResult(status, null);
    }
}
