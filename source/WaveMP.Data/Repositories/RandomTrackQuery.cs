namespace WaveMP.Data.Repositories;

/// <summary>
/// A random selection of the songs of the library for a user ("shuffle all songs"), by the rules of every random
/// selection (see <see cref="Queries.RandomSelection"/>): only songs with an audio file, never a song with the thumbs
/// down of the user, songs with more stars more often.
/// </summary>
/// <param name="UserId">The user the songs are chosen for and whose favorites, ratings and thumbs down the rows
/// carry.</param>
/// <param name="Limit">Maximum number of songs.</param>
/// <param name="MyMusic">Only songs of the "my music" of the user.</param>
/// <param name="SourceId">Only songs of this media source.</param>
public sealed record RandomTrackQuery(Guid UserId, int Limit, bool MyMusic = false, Guid? SourceId = null);
