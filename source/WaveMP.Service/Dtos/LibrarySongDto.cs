namespace WaveMP.Service.Dtos;

/// <summary>
/// A song of the library with the values it is compared by with a wanted song.
/// </summary>
public sealed class LibrarySongDto
{
    /// <summary>
    /// Id of the track.
    /// </summary>
    public required Guid Id { get; init; }

    public required string Title { get; init; }

    /// <summary>
    /// Names of the artists in their order.
    /// </summary>
    public required IReadOnlyList<string> Artists { get; init; }

    /// <summary>
    /// Title of the album; null without album.
    /// </summary>
    public string? Album { get; init; }

    public long? DurationMilliseconds { get; init; }

    /// <summary>
    /// Whether the track has an audio file, so its metadata can be edited.
    /// </summary>
    public required bool HasAudio { get; init; }
}
