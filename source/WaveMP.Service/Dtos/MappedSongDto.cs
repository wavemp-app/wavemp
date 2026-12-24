namespace WaveMP.Service.Dtos;

/// <summary>
/// A row of an imported table with the values the mapping gives it.
/// </summary>
public sealed class MappedSongDto
{
    public required string Title { get; init; }

    /// <summary>
    /// The artists; the album artist if the row names none; empty if unknown.
    /// </summary>
    public required IReadOnlyList<string> Artists { get; init; }

    public string? Album { get; init; }

    public string? AlbumArtist { get; init; }

    public long? DurationMilliseconds { get; init; }

    public int? TrackNumber { get; init; }

    public int? Year { get; init; }

    public string? Isrc { get; init; }

    /// <summary>
    /// Path or address of the file; null without one.
    /// </summary>
    public string? Path { get; init; }

    /// <summary>
    /// Position in its playlist the row names; null without one.
    /// </summary>
    public int? Position { get; init; }

    /// <summary>
    /// Name of its playlist.
    /// </summary>
    public required string Playlist { get; init; }
}
