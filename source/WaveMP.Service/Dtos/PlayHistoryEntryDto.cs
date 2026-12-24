namespace WaveMP.Service.Dtos;

/// <summary>
/// A play of a track in the play history of the current profile.
/// </summary>
public sealed class PlayHistoryEntryDto
{
    /// <summary>
    /// Id of the entry.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// When the play started.
    /// </summary>
    public required DateTimeOffset PlayedAt { get; init; }

    /// <summary>
    /// Whether the play was taken over from the library file of another player instead of being reported by a client;
    /// all plays of a song from such a file carry the time of its last play there.
    /// </summary>
    public required bool Imported { get; init; }

    /// <summary>
    /// The track that was played.
    /// </summary>
    public required TrackDto Track { get; init; }
}
