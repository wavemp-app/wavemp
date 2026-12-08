namespace WaveMP.Service.Dtos;

/// <summary>
/// A song of the library that is similar to a wanted song, but not certainly the same; an admin confirms or dismisses
/// it.
/// </summary>
public sealed class WantedTrackPossibleMatchDto
{
    public required LibrarySongDto Track { get; init; }

    /// <summary>
    /// How similar the two are, from 0 to 100.
    /// </summary>
    public required int Score { get; init; }

    public required DateTimeOffset FoundAt { get; init; }
}
