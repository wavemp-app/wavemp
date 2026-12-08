using WaveMP.Core.Playlists.Playlists;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// A playlist an import created.
/// </summary>
/// <param name="Playlist">The new playlist.</param>
/// <param name="InLibrary">Number of its songs the library has.</param>
/// <param name="Wanted">Number of its songs without file, which wait for their file as wanted songs.</param>
public sealed record ImportedPlaylistResult(PlaylistItem Playlist, int InLibrary, int Wanted);
