using WaveMP.Core.Radio.Selections;
using WaveMP.Data.Projections;

namespace WaveMP.Core.Radio.Services;

/// <summary>
/// The songs a radio chose, in the order they play, with their artist and album, the favorite and rating of the
/// profile and why the radio chose them; empty unless <see cref="Status"/> is <see cref="RadioStatus.Ok"/>.
/// </summary>
public sealed record RadioResult(RadioStatus Status, IReadOnlyList<RadioTrack> Tracks)
{
    public static RadioResult Failed(RadioStatus status)
    {
        return new RadioResult(status, []);
    }
}

/// <summary>
/// A song a radio chose and why.
/// </summary>
public sealed record RadioTrack(TrackRow Track, RadioReason Reason);
