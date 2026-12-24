namespace WaveMP.Service.Dtos;

/// <summary>
/// An uploaded playlist file, kept for its mapping and preview for a while after its last use.
/// </summary>
public sealed class PlaylistUploadDto
{
    public required Guid Id { get; init; }

    /// <summary>
    /// Name of the file as uploaded; null without one.
    /// </summary>
    public string? FileName { get; init; }

    public required PlaylistFileFormatDto Format { get; init; }

    /// <summary>
    /// When the server forgets the file unless it is used before; every use keeps it longer.
    /// </summary>
    public required DateTimeOffset ExpiresAt { get; init; }

    /// <summary>
    /// The proposed mapping of a table (CSV, TSV, JSON); null for a playlist of a fixed format, which needs no
    /// mapping and goes straight to the preview.
    /// </summary>
    public PlaylistMappingDto? Mapping { get; init; }
}
