namespace WaveMP.Data.Projections;

/// <summary>
/// A genre, mood or artist a radio can be started from.
/// </summary>
/// <param name="Id">Id of the genre, mood or artist.</param>
/// <param name="Name">Its name as shown.</param>
/// <param name="TrackCount">Number of songs of the library with it.</param>
public sealed record RadioStationRow(Guid Id, string Name, int TrackCount);
