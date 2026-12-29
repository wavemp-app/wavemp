using WaveMP.Data.Projections;

namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// The proposed genres of the review inbox: which tracks have one, applying them and dismissing them. Applying goes
/// through the metadata editor of several tracks (<see cref="Scanning.Edits.ITrackMetadataBatchEditor"/>): only the
/// audio files are written, never videos, with the previous tags saved first; while automatic organizing is on, the
/// changed tracks are queued to follow the layout template.
/// </summary>
public interface IGenreProposalService
{
    /// <summary>
    /// The open proposals of the tracks that still have no genre, by track.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, GenreProposalRow>> FindAsync(
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes the proposed genres into the tracks (at most <see cref="MaxTracks"/>; duplicates count once), the tracks
    /// with the same genre at once. Applied proposals are closed; proposals of files that cannot be written stay.
    /// </summary>
    Task<GenreProposalApplyResult> ApplyAsync(
        IReadOnlyList<Guid> trackIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Dismisses the open proposal of a track; the track is not looked up again. Returns <c>false</c> if it has none.
    /// </summary>
    Task<bool> DismissAsync(Guid trackId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Most tracks of one request, like the editor of several tracks.
    /// </summary>
    public const int MaxTracks = Scanning.Edits.TrackMetadataBatchRequest.MaxTracks;
}
