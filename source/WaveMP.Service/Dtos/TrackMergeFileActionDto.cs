using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What a merge does with a file: Keep (it is a file of the merged song already), Move (it gets the folder and base
/// name of the merged song and keeps its extension) or Trash (it goes into the trash: an audio file or video the
/// merged song does not keep, or a picture or lyrics file whose name the merged song has already).
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<TrackMergeFileActionDto>))]
public enum TrackMergeFileActionDto
{
    Keep,
    Move,
    Trash,
}
