using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// A field the metadata editor of several tracks changes.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<TrackMetadataBatchFieldDto>))]
public enum TrackMetadataBatchFieldDto
{
    Artists,
    Album,
    AlbumArtists,
    Year,

    /// <summary>
    /// The number of each track in the order of the selection.
    /// </summary>
    TrackNumber,

    DiscNumber,
    Genre,
    Mood,

    /// <summary>
    /// The own cover of each track.
    /// </summary>
    Cover,
}
