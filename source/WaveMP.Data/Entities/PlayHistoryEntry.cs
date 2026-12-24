namespace WaveMP.Data.Entities;

/// <summary>
/// One play of a track by a user: the client reports it once the track has played long enough. The entry disappears
/// with its user and with its track (for example when a rescan no longer finds the track); a track a rescan finds at a
/// new place keeps its id and so its plays. Source of "recently played", the statistics and the recaps, and of
/// scrobbling.
/// </summary>
public class PlayHistoryEntry
{
    public Guid Id { get; set; }

    public required Guid UserId { get; set; }

    public User? User { get; set; }

    public required Guid TrackId { get; set; }

    public Track? Track { get; set; }

    /// <summary>
    /// When the playback of the track started.
    /// </summary>
    public required DateTimeOffset PlayedAt { get; set; }

    /// <summary>
    /// Whether the play was taken over from the library file of another player (see
    /// <see cref="Repositories.ILibraryImportRepository"/>) instead of being reported by a client: such a file only
    /// tells how often and when last a song was played, so all its plays carry the time of the last one. A new import
    /// of the file replaces them; they are never scrobbled.
    /// </summary>
    public bool Imported { get; set; }
}
