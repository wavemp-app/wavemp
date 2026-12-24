using WaveMP.Core.Playlists.Imports.Presets;
using WaveMP.Core.Playlists.Imports.Tables;

namespace WaveMP.Core.Playlists.Imports.Uploads;

/// <summary>
/// The table of an upload read with a mapping: its columns with samples, the mapping as applied and the first songs
/// it gives, for the live preview of the mapping view.
/// </summary>
/// <param name="Table">The table as read.</param>
/// <param name="PresetId">The preset the mapping comes from: the one asked for, or without a mapping of the user the
/// one that recognizes the table; <c>null</c> otherwise.</param>
/// <param name="DetectedPresets">The presets that recognize the table, the best first.</param>
/// <param name="Mapping">The mapping as applied: every column of the table once, in its order.</param>
/// <param name="Samples">The first songs of the table with the mapping.</param>
/// <param name="SongCount">The number of all its songs.</param>
/// <param name="PlaylistCount">The number of the playlists of the songs.</param>
/// <param name="Problems">Why the mapping cannot be imported; empty if it can.</param>
public sealed record PlaylistMappingView(
    PlaylistTable Table,
    string? PresetId,
    IReadOnlyList<PlaylistImportPreset> DetectedPresets,
    IReadOnlyList<ColumnMapping> Mapping,
    IReadOnlyList<MappedSong> Samples,
    int SongCount,
    int PlaylistCount,
    IReadOnlyList<MappingProblem> Problems);
