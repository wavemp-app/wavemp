using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What a radio starts from.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<RadioStationKindDto>))]
public enum RadioStationKindDto
{
    /// <summary>
    /// The personal radio of the profile: music like the music the profile listens to; no seedId.
    /// </summary>
    Personal,

    /// <summary>
    /// Songs of the genre seedId, those the profile likes first.
    /// </summary>
    Genre,

    /// <summary>
    /// Songs of the mood seedId, those the profile likes first.
    /// </summary>
    Mood,

    /// <summary>
    /// Songs of the artist seedId and of similar artists.
    /// </summary>
    Artist,

    /// <summary>
    /// Songs like those of the album seedId; the album itself does not play.
    /// </summary>
    Album,

    /// <summary>
    /// Songs like the song seedId; clients play the song itself first.
    /// </summary>
    Track,
}
