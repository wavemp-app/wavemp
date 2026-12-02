namespace WaveMP.Service.Dtos;

/// <summary>
/// A genre referred to by a group of a list.
/// </summary>
public sealed class GenreReferenceDto
{
    public required Guid Id { get; init; }

    /// <summary>
    /// Name of the genre; use it as filter genre of the lists.
    /// </summary>
    public required string Name { get; init; }
}
