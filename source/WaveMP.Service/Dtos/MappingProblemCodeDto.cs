using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Why a mapping of the columns of a table cannot be imported as it is.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<MappingProblemCodeDto>))]
public enum MappingProblemCodeDto
{
    /// <summary>
    /// No column fills the title.
    /// </summary>
    TitleRequired,

    /// <summary>
    /// Several columns fill a field that takes one (named in field); the first of them counts.
    /// </summary>
    DuplicateField,

    /// <summary>
    /// No row has a title.
    /// </summary>
    NoSongs,
}
