namespace WaveMP.Service.Dtos;

/// <summary>
/// A playlist of a previewed file.
/// </summary>
public sealed class PreviewedPlaylistDto
{
    /// <summary>
    /// Name of the playlist as the file names it, or the file name without extension.
    /// </summary>
    public required string Name { get; init; }

    public required IReadOnlyList<PreviewedSongDto> Songs { get; init; }

    /// <summary>
    /// Number of the songs of the playlist.
    /// </summary>
    public required int SongCount { get; init; }

    /// <summary>
    /// Number of the songs the import takes from the library (status InLibrary).
    /// </summary>
    public required int InLibraryCount { get; init; }

    /// <summary>
    /// Number of the songs the import keeps as wanted songs (status Wanted or Missing).
    /// </summary>
    public required int WantedCount { get; init; }

    /// <summary>
    /// Number of the wanted songs the library may have under other tags (PossibleMatchCount above 0); an admin
    /// decides on them.
    /// </summary>
    public required int PossibleMatchCount { get; init; }
}
