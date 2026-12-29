using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// How the lookup of a genre found the recording of a track at MusicBrainz.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<GenreLookupIdentificationDto>))]
public enum GenreLookupIdentificationDto
{
    /// <summary>
    /// By the MusicBrainz id of the recording in the tags of the audio file.
    /// </summary>
    MusicBrainzId,

    /// <summary>
    /// By a search of MusicBrainz with artist and title whose best result was certain.
    /// </summary>
    Search,

    /// <summary>
    /// By the sound: an AcoustID fingerprint of the audio file.
    /// </summary>
    Fingerprint,
}
