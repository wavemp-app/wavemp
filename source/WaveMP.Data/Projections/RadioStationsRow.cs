namespace WaveMP.Data.Projections;

/// <summary>
/// The genres, moods and artists offered as radios to a user, the most relevant first.
/// </summary>
public sealed record RadioStationsRow(
    IReadOnlyList<RadioStationRow> Genres,
    IReadOnlyList<RadioStationRow> Moods,
    IReadOnlyList<RadioStationRow> Artists);
