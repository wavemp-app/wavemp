namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// The XML export of the library of the Apple music app as far as an import reads it.
/// </summary>
/// <param name="Tracks">The songs of the library in the order of the file.</param>
/// <param name="Playlists">The own playlists of the user, each with the ids of its songs.</param>
internal sealed record AppleMusicLibrary(
    IReadOnlyList<AppleMusicTrack> Tracks,
    IReadOnlyList<AppleMusicPlaylist> Playlists);
