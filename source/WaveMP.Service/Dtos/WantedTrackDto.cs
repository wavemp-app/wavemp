namespace WaveMP.Service.Dtos;

/// <summary>
/// A wanted song in the list of the admin: what it is, which profiles want it in which playlists, since when, and
/// its possible matches in the library.
/// </summary>
public sealed class WantedTrackDto
{
    public required Guid Id { get; init; }

    public required string Title { get; init; }

    /// <summary>
    /// The artists as imported, as one text; null if unknown.
    /// </summary>
    public string? Artist { get; init; }

    public string? Album { get; init; }

    public long? DurationMilliseconds { get; init; }

    /// <summary>
    /// When the song was wanted for the first time.
    /// </summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>
    /// When an admin marked the song as "will not be added"; null while it is wanted.
    /// </summary>
    public DateTimeOffset? DeclinedAt { get; init; }

    /// <summary>
    /// The playlists that want the song.
    /// </summary>
    public required IReadOnlyList<WantedTrackWishDto> Wishes { get; init; }

    /// <summary>
    /// The wishes grouped by profile: each profile once, in the order of its first wish, with its playlists that want
    /// the song, each once.
    /// </summary>
    public required IReadOnlyList<WantedTrackProfileDto> Profiles { get; init; }

    /// <summary>
    /// Its possible matches in the library, the most similar first.
    /// </summary>
    public required IReadOnlyList<WantedTrackPossibleMatchDto> PossibleMatches { get; init; }
}
