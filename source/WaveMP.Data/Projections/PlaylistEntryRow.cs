namespace WaveMP.Data.Projections;

/// <summary>
/// An entry of a playlist: a track, or a wanted song without file.
/// </summary>
/// <param name="Id">Id of the entry.</param>
/// <param name="TrackId">Id of the track; <c>null</c> for an entry of a wanted song.</param>
/// <param name="Position">Index of the entry in the current order of the playlist, starting at 0.</param>
/// <param name="AddedAt">When the entry was added.</param>
/// <param name="WantedTrackId">Id of the wanted song; <c>null</c> for an entry of a track.</param>
public sealed record PlaylistEntryRow(
    Guid Id,
    Guid? TrackId,
    int Position,
    DateTimeOffset AddedAt,
    Guid? WantedTrackId = null);
