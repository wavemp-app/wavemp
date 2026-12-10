using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// How sure the players can be of the song segment of a file, in the order the server checks it: a correction of the
/// admin first, then a waiting analysis, a file without sound or with unreadable sound, a mismatch with the other
/// recording, the whole file, and finally whether the analysis is sure of what it found.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<SongSegmentStateDto>))]
public enum SongSegmentStateDto
{
    /// <summary>
    /// The file waits for a (new) analysis.
    /// </summary>
    Pending,

    /// <summary>
    /// The admin corrected start or end.
    /// </summary>
    Corrected,

    /// <summary>
    /// Nothing points to an intro or outro: the whole file is the song.
    /// </summary>
    WholeFile,

    /// <summary>
    /// The analysis found the song and is sure of it; the players use it.
    /// </summary>
    Sure,

    /// <summary>
    /// The analysis found the song but is not sure of it; the players use the whole file.
    /// </summary>
    Unsure,

    /// <summary>
    /// The file did not match the other recording of the track.
    /// </summary>
    Mismatch,

    /// <summary>
    /// The file has no sound; the whole file counts as the song.
    /// </summary>
    NoSound,

    /// <summary>
    /// The sound could not be read; the whole file counts as the song.
    /// </summary>
    Failed,
}
