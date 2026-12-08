namespace WaveMP.Data.Entities;

/// <summary>
/// A track in a playlist, or a wanted song (see <see cref="WantedTrack"/>): a song an import did not find in the
/// library, which stays at its position until a file of it arrives. Exactly one of <see cref="TrackId"/> and
/// <see cref="WantedTrackId"/> is set. The entry disappears with its playlist and with its track (for example when a
/// rescan no longer finds the track); a track a rescan finds at a new place keeps its id, so the entry stays at its
/// position. When a wanted song gets its track, its entries keep their ids and positions and refer to the track.
/// </summary>
public class PlaylistEntry
{
    public Guid Id { get; set; }

    public required Guid PlaylistId { get; set; }

    public Playlist? Playlist { get; set; }

    /// <summary>
    /// The track of the entry; <c>null</c> for an entry of a wanted song.
    /// </summary>
    public Guid? TrackId { get; set; }

    public Track? Track { get; set; }

    /// <summary>
    /// The wanted song of the entry; <c>null</c> for an entry of a track.
    /// </summary>
    public Guid? WantedTrackId { get; set; }

    public WantedTrack? WantedTrack { get; set; }

    /// <summary>
    /// Place of the entry in the playlist, starting at 0. Entries removed by the database (with their track) leave
    /// gaps until the next change of the playlist closes them; the order is position, then id.
    /// </summary>
    public required int Position { get; set; }

    public required DateTimeOffset AddedAt { get; set; }
}
