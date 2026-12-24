namespace WaveMP.Service.Dtos;

/// <summary>
/// A preset of the playlist import by id and name.
/// </summary>
public sealed class PlaylistImportPresetReferenceDto
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required PlaylistImportPresetKindDto Kind { get; init; }
}
