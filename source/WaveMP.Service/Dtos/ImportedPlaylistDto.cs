namespace WaveMP.Service.Dtos;

/// <summary>
/// A playlist an import created or updated.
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

    /// <summary>
    /// True if the import updated the playlist an earlier import of the same source created.
    /// </summary>
    public required bool Updated { get; init; }
}
