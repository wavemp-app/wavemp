using WaveMP.Core.Playlists.Playlists;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// A playlist an import created or updated.
/// </summary>
/// <param name="Playlist">The playlist.</param>
/// <param name="InLibrary">Number of its songs the library has.</param>
/// <param name="Wanted">Number of its songs without file, which wait for their file as wanted songs.</param>
/// <param name="Updated">Whether the import updated the playlist an earlier import of the same source created,
/// instead of creating a new one.</param>
public sealed record ImportedPlaylistResult(PlaylistItem Playlist, int InLibrary, int Wanted, bool Updated = false);
