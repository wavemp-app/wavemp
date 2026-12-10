namespace WaveMP.Core.Playlists.WantedTracks;

/// <summary>
/// A playlist of a profile that wants a song.
/// </summary>
/// <param name="Id">Id of the playlist.</param>
/// <param name="Name">Name of the playlist.</param>
public sealed record WantedTrackProfilePlaylist(Guid Id, string Name);
