using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What the entries of a group of a list have in common: Album (tracks of one album, with album), Artist (tracks of one
/// artist, or albums of one album artist, with artist), Letter (the letter of the text the list is sorted by, with
/// letter), Year (tracks or albums of one year, with year), Genre (tracks of one genre, with genre) or Unknown (tracks
/// without album and artist, without artist, genre or year, albums without album artist or without year). Clients show
/// their own texts for each kind.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ListGroupKindDto>))]
public enum ListGroupKindDto
{
    Album,
    Artist,
    Letter,
    Year,
    Unknown,
    Genre,
}
