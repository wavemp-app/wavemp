namespace WaveMP.Service.Dtos;

/// <summary>
/// A playlist of a previewed file.
/// </summary>
public sealed class PreviewedPlaylistDto
{
    /// <summary>
    /// Name of the playlist as the file names it, or the file name without extension.
    /// </summary>
    public required string Name { get; init; }

    public required IReadOnlyList<PreviewedSongDto> Songs { get; init; }
}
