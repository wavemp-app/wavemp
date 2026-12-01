using WaveMP.Core.Radio.Stations;

namespace WaveMP.Core.Radio.Selections;

/// <summary>
/// What the radio chooses the next songs for.
/// </summary>
/// <param name="UserId">The user who listens; their history, ratings, favorites and skips count.</param>
/// <param name="Station">The radio.</param>
/// <param name="PlayedTrackIds">The songs the radio played so far, the oldest first. They do not come again while
/// other songs are left.</param>
/// <param name="SkippedTrackIds">The songs of the radio the user skipped; songs of their artists come less often.
/// </param>
/// <param name="ExcludedTrackIds">Songs that must not be chosen, e.g. the songs that already wait in the queue.</param>
/// <param name="Count">Number of songs wanted.</param>
/// <param name="IncludeVideoOnly">Whether songs that only have a music video may be chosen.</param>
public sealed record RadioRequest(
    Guid UserId,
    RadioStation Station,
    IReadOnlyList<Guid> PlayedTrackIds,
    IReadOnlyCollection<Guid> SkippedTrackIds,
    IReadOnlyCollection<Guid> ExcludedTrackIds,
    int Count,
    bool IncludeVideoOnly);
