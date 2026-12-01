using WaveMP.Core.Radio.Stations;

namespace WaveMP.Core.Radio.Services;

/// <summary>
/// Asks for the next songs of a radio.
/// </summary>
/// <param name="Station">The radio.</param>
/// <param name="PlayedTrackIds">The songs the radio played so far, the oldest first; the last
/// <see cref="Selections.RadioLimits.MaxPlayedTracks"/> count.</param>
/// <param name="SkippedTrackIds">The songs of the radio the user skipped.</param>
/// <param name="ExcludedTrackIds">Songs that must not be chosen, e.g. those that already wait in the queue.</param>
/// <param name="Count">Number of songs wanted, see <see cref="Selections.RadioLimits"/>.</param>
public sealed record RadioCommand(
    RadioStation Station,
    IReadOnlyList<Guid> PlayedTrackIds,
    IReadOnlyCollection<Guid> SkippedTrackIds,
    IReadOnlyCollection<Guid> ExcludedTrackIds,
    int Count);
