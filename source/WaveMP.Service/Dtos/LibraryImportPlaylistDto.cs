namespace WaveMP.Service.Dtos;

/// <summary>
/// A playlist of a library file and what the import does or did with it.
/// </summary>
public sealed class LibraryImportPlaylistDto
{
    /// <summary>
    /// The name the playlist gets.
    /// </summary>
    public required string Name { get; init; }

    public required LibraryImportPlaylistStatusDto Status { get; init; }

    /// <summary>
    /// Number of its songs.
    /// </summary>
    public required int SongCount { get; init; }

    /// <summary>
    /// Number of its songs the library has.
    /// </summary>
    public required int InLibraryCount { get; init; }

    /// <summary>
    /// Number of its songs without file, which become (became) wanted songs.
    /// </summary>
    public required int WantedCount { get; init; }

    /// <summary>
    /// The new playlist for the status Imported; otherwise null.
    /// </summary>
    public Guid? PlaylistId { get; init; }
}
