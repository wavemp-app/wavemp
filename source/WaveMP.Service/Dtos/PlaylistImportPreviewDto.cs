namespace WaveMP.Service.Dtos;

/// <summary>
/// The playlists of a file and what an import would do with their songs. Nothing is stored; the client sends the
/// playlists the user picked to the import.
/// </summary>
public sealed class PlaylistImportPreviewDto
{
    public required PlaylistFileFormatDto Format { get; init; }

    public required IReadOnlyList<PreviewedPlaylistDto> Playlists { get; init; }

    /// <summary>
    /// Only for the playlists of a media server: the ratings and plays of their songs that ImportMediaServerStatistics
    /// would take over. Null for files and streaming services.
    /// </summary>
    public MediaServerStatisticsDto? Statistics { get; init; }
}
