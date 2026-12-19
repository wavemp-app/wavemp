using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What kind of merge the songs make: AudioAndVideo when one song brings the audio file and another one the video,
/// SameKind when several songs bring files of the same kind (duplicates), of which the merged song keeps the best.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<TrackMergeKindDto>))]
public enum TrackMergeKindDto
{
    AudioAndVideo,
    SameKind,
}
