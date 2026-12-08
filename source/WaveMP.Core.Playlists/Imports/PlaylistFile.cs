namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// The playlists a file contains.
/// </summary>
/// <param name="Format">The kind of the file.</param>
/// <param name="Playlists">Its playlists; an M3U file has one, a CSV file one per playlist it names, an export of the
/// Apple music app one per playlist of the user (without the library itself, folders and the playlists of the app).
/// </param>
public sealed record PlaylistFile(PlaylistFileFormat Format, IReadOnlyList<ImportedPlaylist> Playlists);
