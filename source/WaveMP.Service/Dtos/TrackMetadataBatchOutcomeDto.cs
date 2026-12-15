using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What the metadata editor of several tracks did with the tags of one track.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<TrackMetadataBatchOutcomeDto>))]
public enum TrackMetadataBatchOutcomeDto
{
    /// <summary>
    /// The changes were written into the audio file.
    /// </summary>
    Written,

    /// <summary>
    /// The track has all values already (or no field changed); its file was not touched.
    /// </summary>
    Unchanged,

    /// <summary>
    /// The track has a video only; tags are never written to videos.
    /// </summary>
    NoAudio,

    /// <summary>
    /// The audio file cannot be written.
    /// </summary>
    NotWritable,

    /// <summary>
    /// The track does not exist (any more).
    /// </summary>
    NotFound,
}
