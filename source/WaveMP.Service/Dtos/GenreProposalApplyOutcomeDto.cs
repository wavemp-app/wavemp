using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What applying the proposed genre did with one track.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<GenreProposalApplyOutcomeDto>))]
public enum GenreProposalApplyOutcomeDto
{
    /// <summary>
    /// The genre was written into the audio file.
    /// </summary>
    Applied,

    /// <summary>
    /// The track has no open proposal (any more), e.g. because it got a genre meanwhile; nothing was written.
    /// </summary>
    NoProposal,

    /// <summary>
    /// The track has a video only; tags are never written to videos.
    /// </summary>
    NoAudio,

    /// <summary>
    /// The audio file cannot be written; the proposal stays.
    /// </summary>
    NotWritable,

    /// <summary>
    /// The track does not exist (any more).
    /// </summary>
    NotFound,
}
