namespace WaveMP.Core.ServiceKeys.Definitions;

/// <summary>
/// A value of the keys of a service that the admin or a profile enters.
/// </summary>
public enum ServiceKeyField
{
    /// <summary>
    /// The API key (Last.fm, fanart.tv, AcoustID) or the personal access token (Discogs).
    /// </summary>
    ApiKey,

    /// <summary>
    /// The shared secret that signs the requests (Last.fm).
    /// </summary>
    SharedSecret,

    /// <summary>
    /// The client ID of a developer app (Spotify) or of an OAuth client (YouTube).
    /// </summary>
    ClientId,

    /// <summary>
    /// The client secret of a developer app (Spotify) or of an OAuth client (YouTube).
    /// </summary>
    ClientSecret,

    /// <summary>
    /// The team ID of the developer account (Apple Music).
    /// </summary>
    TeamId,

    /// <summary>
    /// The ID of the MusicKit key (Apple Music).
    /// </summary>
    KeyId,

    /// <summary>
    /// The private key of the MusicKit key, the content of its .p8 file in PEM format (Apple Music).
    /// </summary>
    PrivateKey,
}
