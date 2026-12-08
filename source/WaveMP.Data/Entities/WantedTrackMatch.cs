namespace WaveMP.Data.Entities;

/// <summary>
/// A song of the library that is similar to a wanted song but does not match it exactly (e.g. the same title and
/// artist with another duration): a possible match the admin confirms (the song then takes over the entries of the
/// wanted song) or dismisses. A dismissed match stays, so it is not offered again. It disappears with the wanted song
/// and with the track.
/// </summary>
public class WantedTrackMatch
{
    public required Guid WantedTrackId { get; set; }

    public WantedTrack? WantedTrack { get; set; }

    public required Guid TrackId { get; set; }

    public Track? Track { get; set; }

    /// <summary>
    /// How similar the two songs are, from 0 to 100.
    /// </summary>
    public required int Score { get; set; }

    /// <summary>
    /// When the match was found.
    /// </summary>
    public required DateTimeOffset FoundAt { get; set; }

    /// <summary>
    /// When the admin dismissed the match; <c>null</c> while it is offered.
    /// </summary>
    public DateTimeOffset? DismissedAt { get; set; }
}
