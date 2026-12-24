using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The step a ripped CD is at while it is processed.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<CdRipStageDto>))]
public enum CdRipStageDto
{
    /// <summary>
    /// The disc is looked up at MusicBrainz and the front cover of its release is fetched.
    /// </summary>
    LookingUp,

    /// <summary>
    /// The tracks are encoded to FLAC, tagged and handed to the import pipeline.
    /// </summary>
    Encoding,
}
