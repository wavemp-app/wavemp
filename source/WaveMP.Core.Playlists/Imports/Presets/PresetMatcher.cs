using WaveMP.Core.Playlists.Imports.Tables;
using WaveMP.Data.Texts;

namespace WaveMP.Core.Playlists.Imports.Presets;

/// <summary>
/// Recognizes the presets of a table by the names of its columns and applies them. A preset is recognized if the table
/// has a header line and a column for every column of the preset, by one of its names (without regard to case,
/// spaces and punctuation); the preset that knows the most columns comes first, a personal one before a shipped one.
/// </summary>
internal static class PresetMatcher
{
    /// <summary>
    /// The presets that recognize the table, the best first.
    /// </summary>
    public static IReadOnlyList<PlaylistImportPreset> Detect(
        PlaylistTable table,
        IEnumerable<PlaylistImportPreset> presets)
    {
        if (!table.HasHeader)
        {
            return [];
        }

        HashSet<string> names = [.. table.Columns.Select(column => KeyOf(column.Name)).OfType<string>()];
        return [.. presets
            .Where(preset => Fits(preset, table) && preset.HasHeader != false && preset.Columns.Count > 0
                && preset.Columns.All(column =>
                    column.Names.Any(name => KeyOf(name) is { } key && names.Contains(key))))
            .OrderByDescending(preset => preset.Columns.Count)
            .ThenBy(preset => preset.Kind == PresetKind.Personal ? 0 : 1)
            .ThenBy(preset => preset.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(preset => preset.Id, StringComparer.Ordinal)];
    }

    /// <summary>
    /// The mapping of the preset for the table: every column with the field of the preset column that names it,
    /// <see cref="PlaylistField.Ignore"/> for the others. A preset without header line names the columns by their keys.
    /// </summary>
    public static IReadOnlyList<ColumnMapping> Apply(PlaylistTable table, PlaylistImportPreset preset)
    {
        bool byKey = preset.HasHeader == false || !table.HasHeader;
        return [.. table.Columns.Select(column =>
        {
            string? key = byKey ? column.Key : KeyOf(column.Name);
            PlaylistField field = key is null
                ? PlaylistField.Ignore
                : preset.Columns.FirstOrDefault(entry => entry.Names.Any(name =>
                    (byKey ? name.Trim() : KeyOf(name)) == key))?.Field ?? PlaylistField.Ignore;
            return new ColumnMapping(column.Key, field);
        })];
    }

    /// <summary>
    /// Whether the preset is for the kind of the table: JSON, or CSV and TSV.
    /// </summary>
    public static bool Fits(PlaylistImportPreset preset, PlaylistTable table)
    {
        return preset.Json == (table.Format == PlaylistFileFormat.Json);
    }

    private static string? KeyOf(string? name)
    {
        return name is null ? null : NameKeys.Of(name);
    }
}
