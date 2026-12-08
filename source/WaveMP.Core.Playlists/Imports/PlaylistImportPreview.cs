namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// The result of reading a playlist file for an import: its playlists with what an import would do with their songs.
/// Nothing is stored.
/// </summary>
/// <param name="Status">Whether the file was read.</param>
/// <param name="Format">The kind of the file, if it was read.</param>
/// <param name="Playlists">Its playlists, if it was read.</param>
public sealed record PlaylistImportPreview(
    PlaylistFileStatus Status,
    PlaylistFileFormat? Format,
    IReadOnlyList<PreviewedPlaylist> Playlists)
{
    public static PlaylistImportPreview Of(PlaylistFileStatus status)
    {
        return new PlaylistImportPreview(status, null, []);
    }
}
