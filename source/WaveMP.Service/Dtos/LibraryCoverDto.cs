namespace WaveMP.Service.Dtos;

/// <summary>
/// The result of setting the cover of an album or a song.
/// </summary>
public sealed class LibraryCoverDto
{
    /// <summary>
    /// Where the new cover is kept.
    /// </summary>
    public required LibraryImageStorageDto Storage { get; init; }
}
