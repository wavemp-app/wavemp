namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// The result of an import of playlists.
/// </summary>
/// <param name="Status">Whether the playlists were created; all or none.</param>
/// <param name="Playlists">The new playlists in the order of the import.</param>
/// <param name="Max">The largest number of songs of a playlist for <see cref="PlaylistImportStatus.Full"/>.</param>
public sealed record PlaylistImportResult(
    PlaylistImportStatus Status,
    IReadOnlyList<ImportedPlaylistResult> Playlists,
    int? Max = null)
{
    public static PlaylistImportResult Of(PlaylistImportStatus status, int? max = null)
    {
        return new PlaylistImportResult(status, [], max);
    }
}
