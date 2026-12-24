namespace WaveMP.Service.Dtos;

/// <summary>
/// A song of a previewed playlist file and what an import would do with it.
/// </summary>
public sealed class PreviewedSongDto
{
    public required string Title { get; init; }

    /// <summary>
    /// The artists as the file names them; empty if unknown.
    /// </summary>
    public required IReadOnlyList<string> Artists { get; init; }

    public string? Album { get; init; }

    public long? DurationMilliseconds { get; init; }

    /// <summary>
    /// Path or address of the file the playlist names; null without one.
    /// </summary>
    public string? Path { get; init; }

    /// <summary>
    /// The International Standard Recording Code, if the source names one.
    /// </summary>
    public string? Isrc { get; init; }

    public required ImportSongStatusDto Status { get; init; }

    /// <summary>
    /// The track of the library, if the library has the song.
    /// </summary>
    public Guid? TrackId { get; init; }

    /// <summary>
    /// Number of similar songs of the library an admin decides on, for a song the library does not have.
    /// </summary>
    public required int PossibleMatchCount { get; init; }
}
