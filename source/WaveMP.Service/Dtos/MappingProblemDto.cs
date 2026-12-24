namespace WaveMP.Service.Dtos;

/// <summary>
/// A problem of a mapping.
/// </summary>
public sealed class MappingProblemDto
{
    public required MappingProblemCodeDto Code { get; init; }

    /// <summary>
    /// The field it concerns, for DuplicateField; null otherwise.
    /// </summary>
    public PlaylistFieldDto? Field { get; init; }
}
