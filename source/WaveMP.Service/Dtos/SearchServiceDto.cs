using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// A service of "Search on ...": one of the default services, whose names the clients show as they are (brand
/// names, not translated), or an own service of the admin (<c>Custom</c>) with a name of its own.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<SearchServiceDto>))]
public enum SearchServiceDto
{
    /// <summary>
    /// YouTube (videos).
    /// </summary>
    YouTube,

    /// <summary>
    /// YouTube Music.
    /// </summary>
    YouTubeMusic,

    /// <summary>
    /// Apple Music and the iTunes Store.
    /// </summary>
    AppleMusic,

    /// <summary>
    /// Amazon Music.
    /// </summary>
    AmazonMusic,

    /// <summary>
    /// Spotify.
    /// </summary>
    Spotify,

    /// <summary>
    /// Deezer.
    /// </summary>
    Deezer,

    /// <summary>
    /// TIDAL.
    /// </summary>
    Tidal,

    /// <summary>
    /// Qobuz (store).
    /// </summary>
    Qobuz,

    /// <summary>
    /// Bandcamp.
    /// </summary>
    Bandcamp,

    /// <summary>
    /// MusicBrainz (recordings for songs, release groups for albums).
    /// </summary>
    MusicBrainz,

    /// <summary>
    /// Discogs (everything for songs, masters for albums).
    /// </summary>
    Discogs,

    /// <summary>
    /// An own service of the admin: a name and an address template with <c>{query}</c>.
    /// </summary>
    Custom,
}
