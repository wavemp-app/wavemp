using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What an import of a library file does with one of its playlists.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<LibraryImportPlaylistStatusDto>))]
public enum LibraryImportPlaylistStatusDto
{
    /// <summary>
    /// Preview: the import creates the playlist.
    /// </summary>
    New,

    /// <summary>
    /// The import created the playlist (see playlistId).
    /// </summary>
    Imported,

    /// <summary>
    /// The profile has a playlist of this name already, e.g. from an earlier import; it is left out.
    /// </summary>
    Exists,

    /// <summary>
    /// The playlist has more songs than a playlist may have, or the import reached the most playlists or songs it
    /// takes; it is left out.
    /// </summary>
    TooLarge,

    /// <summary>
    /// The import did not take over the playlists.
    /// </summary>
    Skipped,
}
