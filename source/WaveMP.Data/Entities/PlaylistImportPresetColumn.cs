namespace WaveMP.Data.Entities;

/// <summary>
/// A column of a personal preset of the playlist import.
/// </summary>
public sealed record PlaylistImportPresetColumn
{
    /// <summary>
    /// The field the column fills, by its name (e.g. <c>Title</c>).
    /// </summary>
    public required string Field { get; init; }

    /// <summary>
    /// The name of the column in the header line, or its number for a table without header line.
    /// </summary>
    public required string Name { get; init; }
}
