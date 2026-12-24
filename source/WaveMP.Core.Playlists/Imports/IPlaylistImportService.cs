namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// Imports playlists of other players and services into the playlists of a profile. Every song is found in the
/// library by its normalized title and artist, plus album and duration if known (see
/// <see cref="Metadata.Matches.SongMatcher"/>), or by the path of its file. A song the library does not have becomes a
/// wanted song without file (see <see cref="Data.Entities.WantedTrack"/>) at its position, or refers to the wanted
/// song of an earlier import; a file found later is attached to it.
/// </summary>
public interface IPlaylistImportService
{
    /// <summary>
    /// Reads the playlists of a file (see <see cref="PlaylistFileReader"/>; a table is mapped by its preset or the
    /// names of its columns) and tells for each song whether the library has it. Nothing is stored.
    /// </summary>
    Task<PlaylistImportPreview> PreviewAsync(
        byte[] content,
        string? fileName,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tells for each song of the playlists read from a file whether the library has it; playlists without songs are
    /// left out, and more playlists or songs than an import takes are refused. Nothing is stored.
    /// </summary>
    Task<PlaylistImportPreview> PreviewAsync(
        PlaylistFileFormat format,
        IReadOnlyList<ImportedPlaylist> playlists,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates the playlists for the profile, all or none.
    /// </summary>
    Task<PlaylistImportResult> ImportAsync(
        Guid userId,
        IReadOnlyList<ImportedPlaylist> playlists,
        CancellationToken cancellationToken = default);
}
