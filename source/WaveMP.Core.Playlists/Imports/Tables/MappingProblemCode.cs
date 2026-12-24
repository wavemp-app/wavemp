namespace WaveMP.Core.Playlists.Imports.Tables;

/// <summary>
/// Why a mapping cannot be imported as it is.
/// </summary>
public enum MappingProblemCode
{
    /// <summary>
    /// No column fills the title.
    /// </summary>
    TitleRequired,

    /// <summary>
    /// Several columns fill a field that takes one; the first of them counts.
    /// </summary>
    DuplicateField,

    /// <summary>
    /// No row has a title.
    /// </summary>
    NoSongs,
}
