namespace WaveMP.Data.Entities;

/// <summary>
/// The result of looking up the missing genre of a track online, one per track: the proposed genre with its source,
/// or that nothing was found. The lookup job skips tracks with a proposal or a dismissed one and looks up tracks again
/// whose lookup found nothing a while ago. Removed with its track; kept when a rescan finds the track at a new place,
/// because the track keeps its id.
/// </summary>
public class GenreLookup
{
    public required Guid TrackId { get; set; }

    public Track? Track { get; set; }

    public required GenreLookupStatus Status { get; set; }

    /// <summary>
    /// The proposed genre as it is written into the file; <c>null</c> if nothing was found.
    /// </summary>
    public string? Genre { get; set; }

    /// <summary>
    /// Where the proposed genre comes from; <c>null</c> if nothing was found.
    /// </summary>
    public GenreProposalSource? Source { get; set; }

    /// <summary>
    /// How the recording of the track was found at MusicBrainz; <c>null</c> if it was not found.
    /// </summary>
    public GenreLookupIdentification? Identification { get; set; }

    /// <summary>
    /// The MusicBrainz id of the recording the lookup used; <c>null</c> if it was not found.
    /// </summary>
    public Guid? RecordingId { get; set; }

    /// <summary>
    /// When the track was looked up.
    /// </summary>
    public required DateTimeOffset LookedUpAt { get; set; }
}
