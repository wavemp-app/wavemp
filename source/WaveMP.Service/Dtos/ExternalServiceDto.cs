using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// An external service whose keys are kept in the settings of services.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ExternalServiceDto>))]
public enum ExternalServiceDto
{
    /// <summary>
    /// The API account of Last.fm (API key and shared secret), a key of the server. Profiles need it to connect
    /// Last.fm for scrobbling. Can also be set with the environment variables LASTFM_API_KEY and LASTFM_SHARED_SECRET,
    /// which then replace the settings.
    /// </summary>
    LastFm,

    /// <summary>
    /// The personal API key of fanart.tv, a key of the server. Only with it does the online lookup of artist pictures
    /// ask fanart.tv.
    /// </summary>
    FanartTv,
}
