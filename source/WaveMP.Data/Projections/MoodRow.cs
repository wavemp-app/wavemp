namespace WaveMP.Data.Projections;

/// <summary>
/// A mood of the tracks.
/// </summary>
/// <param name="Id">Id of the mood.</param>
/// <param name="Name">Name of the mood as first found in the tracks.</param>
/// <param name="TrackCount">Number of tracks with the mood.</param>
/// <param name="AlbumCount">Number of albums with tracks of the mood.</param>
public sealed record MoodRow(Guid Id, string Name, int TrackCount, int AlbumCount);
