namespace WaveMP.Service.Dtos;

/// <summary>
/// A playlist an import created.
/// </summary>
public sealed class ImportedPlaylistDto
{
    public required PlaylistDto Playlist { get; init; }

    /// <summary>
    /// Number of its songs the library has.
    /// </summary>
    public required int InLibraryCount { get; init; }

    /// <summary>
    /// Number of its songs without file, which wait for their file as wanted songs.
    /// </summary>
    public required int WantedCount { get; init; }
}
