namespace WaveMP.Service.Dtos;

/// <summary>
/// The result of an import of playlists.
/// </summary>
public sealed class PlaylistImportDto
{
    /// <summary>
    /// The new and updated playlists in the order of the import.
    /// </summary>
    public required IReadOnlyList<ImportedPlaylistDto> Playlists { get; init; }
}
