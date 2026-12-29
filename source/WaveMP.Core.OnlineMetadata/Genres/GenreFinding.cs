using WaveMP.Data.Entities;

namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// How the lookup of the genre of one track ended.
/// </summary>
public enum GenreFindingOutcome
{
    /// <summary>
    /// A genre was found.
    /// </summary>
    Found,

    /// <summary>
    /// Every step was asked and none knows a genre; the genre stays unknown.
    /// </summary>
    NotFound,

    /// <summary>
    /// Nothing was found, but an optional service (AcoustID, Last.fm, Discogs) could not be asked; the track is looked
    /// up again by the next run.
    /// </summary>
    Incomplete,

    /// <summary>
    /// The lookup was switched off meanwhile; nothing was asked any more.
    /// </summary>
    Disabled,

    /// <summary>
    /// MusicBrainz cannot be reached or limits the requests; the run stops.
    /// </summary>
    Unavailable,
}

/// <summary>
/// The result of the lookup of the genre of one track.
/// </summary>
/// <param name="Outcome">How it ended.</param>
/// <param name="Genre">
/// The genre found, as it is written into the file; only with <see cref="GenreFindingOutcome.Found"/>.
/// </param>
/// <param name="Source">Where the genre comes from; only with <see cref="GenreFindingOutcome.Found"/>.</param>
/// <param name="Identification">How the recording was found at MusicBrainz, or <c>null</c>.</param>
/// <param name="RecordingId">The recording at MusicBrainz, or <c>null</c>.</param>
public sealed record GenreFinding(
    GenreFindingOutcome Outcome,
    string? Genre = null,
    GenreProposalSource? Source = null,
    GenreLookupIdentification? Identification = null,
    Guid? RecordingId = null)
{
    /// <summary>
    /// How long the service that stopped the run still limits the requests, if it named it.
    /// </summary>
    public TimeSpan? RetryAfter { get; init; }
}
