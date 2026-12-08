namespace WaveMP.Core.Metadata.Matches;

/// <summary>
/// The result of a comparison of two songs.
/// </summary>
/// <param name="Kind">Whether they are the same song, maybe the same or another one.</param>
/// <param name="Score">How similar they are, from 0 to 100, by title, artist, album and duration as far as both know
/// them.</param>
public sealed record SongMatch(SongMatchKind Kind, int Score)
{
    public static SongMatch None { get; } = new(SongMatchKind.None, 0);
}
