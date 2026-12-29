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

    /// <summary>
    /// The developer app of a profile at Spotify (client ID and client secret). Every profile creates its own app,
    /// since an app in the development mode of Spotify only allows a few users; with it the profile connects its own
    /// Spotify account and controls its playback from WaveMP.
    /// </summary>
    Spotify,

    /// <summary>
    /// The MusicKit key of the server at Apple (team ID, key ID and private key), which signs the developer tokens
    /// that Apple Music on the web needs. Optional: the key belongs to a paid Apple developer account.
    /// </summary>
    AppleMusic,

    /// <summary>
    /// The OAuth client of the server in a Google Cloud project with the YouTube Data API (client ID and client
    /// secret). With it every profile connects its own Google account and imports the playlists of YouTube Music; the
    /// daily quota of the API belongs to the project.
    /// </summary>
    YouTube,

    /// <summary>
    /// The API key of an application at AcoustID, with which the lookup of missing genres identifies songs by their
    /// sound (a fingerprint of the audio file).
    /// </summary>
    AcoustId,

    /// <summary>
    /// The personal access token of a Discogs account, with which the lookup of missing genres asks Discogs for the
    /// genre and style of a release.
    /// </summary>
    Discogs,
}
