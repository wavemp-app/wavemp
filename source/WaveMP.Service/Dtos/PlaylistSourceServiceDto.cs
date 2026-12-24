using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// A streaming service playlists are imported from.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<PlaylistSourceServiceDto>))]
public enum PlaylistSourceServiceDto
{
    Spotify,

    AppleMusic,
}
