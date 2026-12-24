namespace WaveMP.Service.Dtos;

/// <summary>
/// A playlist of a previewed file or streaming service.
/// </summary>
public sealed class PreviewedPlaylistDto
{
    /// <summary>
    /// Name of the playlist as the file or service names it, or the file name without extension; the name of now of
    /// the playlist an import updates (ExistingPlaylistId). Empty for the saved songs of a service, which clients name
    /// in the language of the user.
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

    /// <summary>
    /// The playlist of a streaming service it was read from; null for a file. Clients pass it on to the import.
    /// </summary>
    public PlaylistSourceDto? Source { get; init; }

    /// <summary>
    /// What it is at the service; null for a file.
    /// </summary>
    public ServicePlaylistKindDto? SourceKind { get; init; }

    /// <summary>
    /// The playlist of the profile an earlier import of the same source created, which the import updates instead of
    /// creating a new one; null otherwise.
    /// </summary>
    public Guid? ExistingPlaylistId { get; init; }
}
