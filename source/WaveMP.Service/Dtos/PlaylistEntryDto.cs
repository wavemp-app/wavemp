namespace WaveMP.Service.Dtos;

/// <summary>
/// An entry of a playlist: a track at a position, or a wanted song without file (e.g. a song of an imported playlist
/// the library did not have). Exactly one of track and wanted song is set. The same track can have several entries.
/// </summary>
public sealed class PlaylistEntryDto
{
    /// <summary>
    /// Id of the entry; it stays the same when the entry moves.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// Position of the entry in the playlist, starting at 0.
    /// </summary>
    public required int Position { get; init; }

    public required DateTimeOffset AddedAt { get; init; }

    /// <summary>
    /// The track of the entry; null for a wanted song without file.
    /// </summary>
    public TrackDto? Track { get; init; }

    /// <summary>
    /// The wanted song of the entry, which the library has no file of; null for a track. Clients show it greyed out,
    /// do not play it and skip it during playback.
    /// </summary>
    public WantedTrackSummaryDto? WantedTrack { get; init; }
}
