namespace WaveMP.Core.Trash.Deletions;

/// <summary>
/// The outcome of a deletion or its preview, with what it removes when it is <see cref="TrackDeletionStatus.Done"/>.
/// </summary>
public sealed record TrackDeletionResult(TrackDeletionStatus Status, TrackDeletionPreview? Preview)
{
    public static TrackDeletionResult Failure(TrackDeletionStatus status)
    {
        return new TrackDeletionResult(status, null);
    }
}
