namespace WaveMP.Core.Merging.Splits;

/// <summary>
/// The outcome of a split or its preview, with what it does (or did) when it is <see cref="TrackSplitStatus.Done"/>.
/// </summary>
public sealed record TrackSplitResult(TrackSplitStatus Status, TrackSplitPreview? Preview)
{
    public static TrackSplitResult Failure(TrackSplitStatus status)
    {
        return new TrackSplitResult(status, null);
    }
}
