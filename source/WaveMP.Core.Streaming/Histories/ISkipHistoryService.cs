namespace WaveMP.Core.Streaming.Histories;

/// <summary>
/// The skips of the users: songs they moved on from before the play counted for the history. The radio ranks songs a
/// user often skips lower; skips are never shown.
/// </summary>
public interface ISkipHistoryService
{
    /// <summary>
    /// Records a skip of the track at <paramref name="skippedAt"/> (now if <c>null</c>); the time may lie as far in
    /// the past as the time of a reported play.
    /// </summary>
    /// <exception cref="Data.Repositories.UserNotFoundException">The user does not exist.</exception>
    Task<SkipStatus> RecordAsync(
        Guid userId,
        Guid trackId,
        DateTimeOffset? skippedAt,
        CancellationToken cancellationToken = default);
}
