using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Where the own cover of a song comes from.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<TrackOwnCoverKindDto>))]
public enum TrackOwnCoverKindDto
{
    /// <summary>
    /// The song has no cover of its own.
    /// </summary>
    None,

    /// <summary>
    /// Its picture file with the base name of the song (<c>Song.jpg</c>).
    /// </summary>
    File,

    /// <summary>
    /// Its picture kept in the data folder of WaveMP, because the media folder could not be written.
    /// </summary>
    DataFolder,

    /// <summary>
    /// The picture embedded in its audio or video file. WaveMP only reads it; KeepTrackEmbeddedCover writes it as the
    /// picture file of the song.
    /// </summary>
    Embedded,
}
