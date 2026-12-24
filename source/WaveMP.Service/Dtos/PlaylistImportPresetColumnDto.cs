namespace WaveMP.Service.Dtos;

/// <summary>
/// A column a preset of the playlist import knows.
/// </summary>
public sealed class PlaylistImportPresetColumnDto
{
    /// <summary>
    /// The field the column fills; Ignore for a column that only helps to recognize the export.
    /// </summary>
    public required PlaylistFieldDto Field { get; init; }

    /// <summary>
    /// Its names in the header line (compared without regard to case, spaces and punctuation), or its number for a
    /// table without header line.
    /// </summary>
    public required IReadOnlyList<string> Names { get; init; }
}
