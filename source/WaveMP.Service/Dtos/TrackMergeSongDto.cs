namespace WaveMP.Service.Dtos;

/// <summary>
/// A song of a merge or split.
/// </summary>
public sealed class TrackMergeSongDto
{
    /// <summary>
    /// Id of the song.
    /// </summary>
    public required Guid TrackId { get; init; }

    /// <summary>
    /// Its title.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Name of its first artist; null if unknown.
    /// </summary>
    public string? ArtistName { get; init; }

    /// <summary>
    /// Its duration in milliseconds; null if unknown.
    /// </summary>
    public long? DurationMilliseconds { get; init; }

    /// <summary>
    /// Whether the song keeps its id: the song that stays of a merge, or the song that is split.
    /// </summary>
    public required bool Stays { get; init; }
}
