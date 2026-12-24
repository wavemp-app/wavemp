using WaveMP.Core.Playlists.Imports.Tables;

namespace WaveMP.Core.Playlists.Imports.Presets;

/// <summary>
/// A column a preset knows.
/// </summary>
/// <param name="Field">The field the column fills; <see cref="PlaylistField.Ignore"/> for a column that only helps to
/// recognize the export.</param>
/// <param name="Names">The names of the column in the header line, e.g. in the languages of the tool (compared without
/// regard to case, spaces and punctuation); for a table without header line its key (the number of the column).
/// </param>
public sealed record PresetColumn(PlaylistField Field, IReadOnlyList<string> Names);
