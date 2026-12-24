namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// A playlist of an export of the Apple music app.
/// </summary>
/// <param name="Name">Its name.</param>
/// <param name="TrackIds">The ids of its songs in their order (see <see cref="AppleMusicTrack.Id"/>); a song may appear
/// more than once.</param>
internal sealed record AppleMusicPlaylist(string Name, IReadOnlyList<long> TrackIds);
