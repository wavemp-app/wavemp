namespace WaveMP.Core.Metadata.Matches;

/// <summary>
/// Title, artist, album and duration of two songs side by side, each compared by the rules of
/// <see cref="SongMatcher"/>: names by their normalized forms, albums also without additions and durations within
/// <see cref="SongMatcher.DurationTolerance"/>.
/// </summary>
/// <param name="Title">Whether the titles agree.</param>
/// <param name="Artist">Whether an artist agrees.</param>
/// <param name="Album">Whether the albums agree.</param>
/// <param name="Duration">Whether the durations agree.</param>
public sealed record SongComparison(
    SongFieldAgreement Title,
    SongFieldAgreement Artist,
    SongFieldAgreement Album,
    SongFieldAgreement Duration);
