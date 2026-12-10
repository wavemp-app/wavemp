using WaveMP.Core.Metadata.Matches;
using WaveMP.Data.Projections;

namespace WaveMP.Core.Playlists.WantedTracks;

/// <summary>
/// A song of the library that may be a wanted song, for the admin to compare side by side.
/// </summary>
/// <param name="Song">The song of the library.</param>
/// <param name="Score">How similar the two are, from 0 to 100.</param>
/// <param name="FoundAt">When the match was found.</param>
/// <param name="Comparison">Title, artist, album and duration of the two, each marked as agreeing, differing or
/// unknown by the rules the import matches songs with.</param>
public sealed record WantedTrackPossibleMatch(
    LibrarySongRow Song,
    int Score,
    DateTimeOffset FoundAt,
    SongComparison Comparison);
