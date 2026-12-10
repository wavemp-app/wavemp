namespace WaveMP.Service.Dtos;

/// <summary>
/// A playlist as other entries refer to it.
/// </summary>
public sealed class PlaylistReferenceDto
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }
}
