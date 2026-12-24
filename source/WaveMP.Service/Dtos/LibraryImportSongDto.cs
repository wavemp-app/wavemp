namespace WaveMP.Service.Dtos;

/// <summary>
/// A song of a library file, as the file names it.
/// </summary>
public sealed class LibraryImportSongDto
{
    public required string Title { get; init; }

    /// <summary>
    /// The artists; empty if unknown.
    /// </summary>
    public required IReadOnlyList<string> Artists { get; init; }

    /// <summary>
    /// The album; null if unknown.
    /// </summary>
    public string? Album { get; init; }

    /// <summary>
    /// The duration in milliseconds; null if unknown.
    /// </summary>
    public long? DurationMilliseconds { get; init; }
}
