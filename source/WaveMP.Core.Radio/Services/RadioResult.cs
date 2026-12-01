using WaveMP.Data.Projections;

namespace WaveMP.Core.Radio.Services;

/// <summary>
/// The songs a radio chose, in the order they play, with their artist and album and the favorite and rating of the
/// profile; empty unless <see cref="Status"/> is <see cref="RadioStatus.Ok"/>.
/// </summary>
public sealed record RadioResult(RadioStatus Status, IReadOnlyList<TrackRow> Tracks)
{
    public static RadioResult Failed(RadioStatus status)
    {
        return new RadioResult(status, []);
    }
}
