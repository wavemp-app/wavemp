using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What a song shows as its cover (GetTrackCover).
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<TrackShownCoverDto>))]
public enum TrackShownCoverDto
{
    /// <summary>
    /// Nothing: clients show their placeholder.
    /// </summary>
    None,

    /// <summary>
    /// The picture of its album (GetAlbumCover).
    /// </summary>
    Album,

    /// <summary>
    /// Its own cover (GetTrackOwnCover), because its album has no picture or it has no album.
    /// </summary>
    Own,
}
