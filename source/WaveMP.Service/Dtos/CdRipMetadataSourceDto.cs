using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Where the tags of a ripped CD came from.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<CdRipMetadataSourceDto>))]
public enum CdRipMetadataSourceDto
{
    /// <summary>
    /// The release of MusicBrainz that has the disc.
    /// </summary>
    MusicBrainz,

    /// <summary>
    /// The CD-Text of the disc, since MusicBrainz had no match.
    /// </summary>
    CdText,

    /// <summary>
    /// Neither: the files only have their track numbers and are named after them.
    /// </summary>
    None,
}
