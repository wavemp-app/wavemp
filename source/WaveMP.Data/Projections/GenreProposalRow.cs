using WaveMP.Data.Entities;

namespace WaveMP.Data.Projections;

/// <summary>
/// The proposed genre of a track whose genre is still unknown.
/// </summary>
/// <param name="TrackId">Id of the track.</param>
/// <param name="Genre">The proposed genre.</param>
/// <param name="Source">Where it comes from.</param>
/// <param name="Identification">How the recording of the track was found, or <c>null</c> if the genre comes from
/// the artist or the names alone.</param>
/// <param name="LookedUpAt">When the track was looked up.</param>
public sealed record GenreProposalRow(
    Guid TrackId,
    string Genre,
    GenreProposalSource Source,
    GenreLookupIdentification? Identification,
    DateTimeOffset LookedUpAt);
