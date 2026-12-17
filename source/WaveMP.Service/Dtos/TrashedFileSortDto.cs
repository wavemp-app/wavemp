using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Sort key of the files in the trash. TrashedAt: when the file was moved into the trash; Path: its original path;
/// Size: its size.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<TrashedFileSortDto>))]
public enum TrashedFileSortDto
{
    TrashedAt,
    Path,
    Size,
}
