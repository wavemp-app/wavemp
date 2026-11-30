namespace WaveMP.Core.ServiceKeys.Definitions;

/// <summary>
/// A value of the keys of a service that the admin or a profile enters.
/// </summary>
public enum ServiceKeyField
{
    /// <summary>
    /// The API key (Last.fm, fanart.tv).
    /// </summary>
    ApiKey,

    /// <summary>
    /// The shared secret that signs the requests (Last.fm).
    /// </summary>
    SharedSecret,
}
