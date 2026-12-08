namespace WaveMP.Core.Metadata.Matches;

/// <summary>
/// The best songs for a wanted or imported song (see <see cref="SongMatcher.Best"/>).
/// </summary>
/// <param name="HasExact">Whether a song is exactly the song.</param>
/// <param name="Exact">That song, if <paramref name="HasExact"/>; otherwise the default.</param>
/// <param name="Possible">Without an exact song, the similar ones, the most similar first; empty otherwise.</param>
public sealed record SongChoice<T>(bool HasExact, T Exact, IReadOnlyList<PossibleSong<T>> Possible);

/// <summary>
/// A song that may be the wanted or imported song.
/// </summary>
/// <param name="Song">The song.</param>
/// <param name="Score">How similar it is, from 0 to 100.</param>
public sealed record PossibleSong<T>(T Song, int Score);
