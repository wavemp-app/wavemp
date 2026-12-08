using WaveMP.Data.Projections;

namespace WaveMP.Core.Playlists.WantedTracks;

/// <summary>
/// A song of the library that may be a wanted song, for the admin to compare side by side.
/// </summary>
/// <param name="Song">The song of the library.</param>
/// <param name="Score">How similar the two are, from 0 to 100.</param>
/// <param name="FoundAt">When the match was found.</param>
public sealed record WantedTrackPossibleMatch(LibrarySongRow Song, int Score, DateTimeOffset FoundAt);
