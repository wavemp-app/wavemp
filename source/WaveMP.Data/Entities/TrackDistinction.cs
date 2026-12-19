namespace WaveMP.Data.Entities;

/// <summary>
/// Two songs an admin marked as "not the same song": the duplicate suggestions never propose them as duplicates of
/// each other again, neither the review area nor the library check. Made by a split (the original song and the new
/// one) or when the admin dismisses a suggestion; the admin can take it back. The pair is stored once, with the
/// smaller id (by <see cref="Guid.CompareTo(Guid)"/>) first. Removed with either song; a merge moves the pairs of the
/// songs that go to the song that stays.
/// </summary>
public class TrackDistinction
{
    /// <summary>
    /// The song with the smaller id.
    /// </summary>
    public required Guid FirstTrackId { get; set; }

    public Track? FirstTrack { get; set; }

    /// <summary>
    /// The song with the larger id.
    /// </summary>
    public required Guid SecondTrackId { get; set; }

    public Track? SecondTrack { get; set; }

    /// <summary>
    /// How the pair came about. Stored as its name.
    /// </summary>
    public required TrackDistinctionOrigin Origin { get; set; }

    /// <summary>
    /// When the pair was marked.
    /// </summary>
    public required DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// The two ids of a pair in the order they are stored in: the smaller one first.
    /// </summary>
    public static (Guid First, Guid Second) Order(Guid trackId, Guid otherTrackId)
    {
        return trackId.CompareTo(otherTrackId) < 0 ? (trackId, otherTrackId) : (otherTrackId, trackId);
    }
}
