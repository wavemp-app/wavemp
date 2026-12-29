namespace WaveMP.Service.Dtos;

/// <summary>
/// A genre the lookup of missing genres found for a track whose genre is unknown; it waits for an admin to apply
/// (ApplyGenreProposals) or dismiss (DismissGenreProposal) it.
/// </summary>
public sealed class GenreProposalDto
{
    /// <summary>
    /// The proposed genre, as it would be written into the audio file.
    /// </summary>
    public required string Genre { get; init; }

    /// <summary>
    /// Where the genre comes from.
    /// </summary>
    public required GenreProposalSourceDto Source { get; init; }

    /// <summary>
    /// How the recording was found at MusicBrainz; null if the genre comes from the artist or the names alone.
    /// </summary>
    public GenreLookupIdentificationDto? Identification { get; init; }

    /// <summary>
    /// When the track was looked up.
    /// </summary>
    public required DateTimeOffset LookedUpAt { get; init; }
}
