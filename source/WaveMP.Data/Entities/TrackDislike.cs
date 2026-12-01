namespace WaveMP.Data.Entities;

/// <summary>
/// A thumbs down of a user for a track: a random selection never chooses the track for this user, while explicit
/// playback (album, playlist, artist, single song) still plays it. A track is either a favorite of the user or
/// disliked, never both: marking one removes the other (see <see cref="Repositories.ITrackDislikeRepository"/> and
/// <see cref="Repositories.IFavoriteRepository"/>). The thumbs down is private to the user. It disappears with its user
/// and with its track; a track a rescan finds at a new place keeps its id and so its thumbs down.
/// </summary>
public class TrackDislike
{
    public required Guid UserId { get; set; }

    public User? User { get; set; }

    public required Guid TrackId { get; set; }

    public Track? Track { get; set; }

    /// <summary>
    /// When the user gave the thumbs down; giving it again keeps the time.
    /// </summary>
    public required DateTimeOffset CreatedAt { get; set; }
}
