namespace WaveMP.Data.Entities;

/// <summary>
/// An external service whose keys WaveMP keeps in its settings of services (see <see cref="ServiceKey"/>).
/// </summary>
public enum ExternalService
{
    /// <summary>
    /// The API account of Last.fm (API key and shared secret), which every profile needs to connect Last.fm.
    /// </summary>
    LastFm,

    /// <summary>
    /// The personal API key of fanart.tv for the online lookup of artist pictures.
    /// </summary>
    FanartTv,
}
