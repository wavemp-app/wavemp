namespace WaveMP.Data.Projections;

/// <summary>
/// How a user listened to a track: how often it played, when last, and how often the user skipped it.
/// </summary>
/// <param name="Plays">Number of plays of the user.</param>
/// <param name="LastPlayedAt">The last play of the user; <c>null</c> if never played.</param>
/// <param name="Skips">Number of skips of the user.</param>
public sealed record RadioTrackStats(int Plays, DateTimeOffset? LastPlayedAt, int Skips)
{
    /// <summary>
    /// A track the user never played nor skipped.
    /// </summary>
    public static RadioTrackStats None { get; } = new(0, null, 0);
}
