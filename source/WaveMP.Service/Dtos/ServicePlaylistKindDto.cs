using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What a list of songs of a streaming service is.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ServicePlaylistKindDto>))]
public enum ServicePlaylistKindDto
{
    /// <summary>
    /// A playlist of the account.
    /// </summary>
    Playlist,

    /// <summary>
    /// The saved songs of the account ("Liked Songs" at Spotify, the liked music at YouTube). It has no name of its
    /// own; clients name it in the language of the user.
    /// </summary>
    LikedSongs,
}
