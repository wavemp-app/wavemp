using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Kind of the tables a preset of the playlist import is for.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<PlaylistTableKindDto>))]
public enum PlaylistTableKindDto
{
    /// <summary>
    /// CSV and TSV; columns are named by the header line, or by their numbers without one.
    /// </summary>
    Delimited,

    /// <summary>
    /// JSON; columns are named by their paths.
    /// </summary>
    Json,
}
