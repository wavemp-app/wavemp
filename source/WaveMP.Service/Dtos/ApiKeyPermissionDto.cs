using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What a personal API key allows. Every endpoint that accepts API keys names the permission it needs in its security
/// requirement <c>ApiKey</c>. A key never allows more than its profile may do: a permission the profile loses no
/// longer applies to its keys.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ApiKeyPermissionDto>))]
public enum ApiKeyPermissionDto
{
    /// <summary>
    /// Read the library and the own data of the profile (the GET endpoints): songs, albums, artists, playlists,
    /// favorites, statistics and the media of the songs.
    /// </summary>
    ReadLibrary,

    /// <summary>
    /// Control the playback: the devices of the profile and the tickets of their real-time connection, the saved
    /// playback state, the songs of the radio and of autoplay, and the plays and skips the profile reports.
    /// </summary>
    ControlPlayback,

    /// <summary>
    /// Change the own collection and settings of the profile (the other endpoints of the profile): favorites,
    /// ratings, playlists, own albums and settings.
    /// </summary>
    ManageCollection,

    /// <summary>
    /// Import audio and video files into the library (<c>/api/v1/imports</c>); only for profiles that may import
    /// files.
    /// </summary>
    Upload,

    /// <summary>
    /// Everything the administration offers; only for admin profiles. A key without it acts as a profile without the
    /// admin role.
    /// </summary>
    Admin,
}
