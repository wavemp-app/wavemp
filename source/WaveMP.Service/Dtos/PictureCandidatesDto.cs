namespace WaveMP.Service.Dtos;

/// <summary>
/// The releases whose covers may be the picture of a song or album, each once, the best first (at most 20).
/// </summary>
public sealed class PictureCandidatesDto
{
    public required IReadOnlyList<PictureCandidateDto> Candidates { get; init; }
}
