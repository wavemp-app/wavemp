using WaveMP.Data.Projections;

namespace WaveMP.Core.Playlists.Playlists;

/// <summary>
/// An entry of a playlist with its track, or with its wanted song without file.
/// </summary>
/// <param name="Entry">The entry with its position.</param>
/// <param name="Track">The track of the entry; <c>null</c> for an entry of a wanted song.</param>
/// <param name="WantedTrack">The wanted song of the entry; <c>null</c> for an entry of a track.</param>
public sealed record PlaylistEntryItem(PlaylistEntryRow Entry, TrackRow? Track, WantedTrackRow? WantedTrack = null);
