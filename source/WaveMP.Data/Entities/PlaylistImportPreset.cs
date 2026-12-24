namespace WaveMP.Data.Entities;

/// <summary>
/// A mapping of the columns of an imported table that a profile saved as its own preset of the playlist import. Format,
/// separator and fields are stored as their names; the import reads them (WaveMP.Core.Playlists). Deleting the
/// profile removes its presets.
/// </summary>
public class PlaylistImportPreset
{
    /// <summary>
    /// Longest name of a preset.
    /// </summary>
    public const int NameMaxLength = 100;

    /// <summary>
    /// Longest name of a separator.
    /// </summary>
    public const int DelimiterMaxLength = 16;

    public Guid Id { get; set; }

    public required Guid UserId { get; set; }

    public User? User { get; set; }

    /// <summary>
    /// The name the profile gave the preset.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// Whether it is for JSON files; otherwise for CSV and TSV.
    /// </summary>
    public required bool Json { get; set; }

    /// <summary>
    /// The separator of the fields (e.g. <c>Semicolon</c>); <c>null</c> to detect it.
    /// </summary>
    public string? Delimiter { get; set; }

    /// <summary>
    /// Whether the tables have a header line; <c>null</c> to detect it.
    /// </summary>
    public bool? HasHeader { get; set; }

    /// <summary>
    /// The columns of the preset in their order.
    /// </summary>
    public List<PlaylistImportPresetColumn> Columns { get; set; } = [];

    public required DateTimeOffset CreatedAt { get; set; }
}
