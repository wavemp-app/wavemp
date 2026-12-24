using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Separator of the fields of a delimited table.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<TableDelimiterDto>))]
public enum TableDelimiterDto
{
    Comma,
    Semicolon,
    Tab,
    Pipe,
}
