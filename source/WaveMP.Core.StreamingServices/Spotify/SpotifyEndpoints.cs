namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// The official addresses of Spotify: the accounts service (authorization and tokens) and the Web API.
/// </summary>
public static class SpotifyEndpoints
{
    /// <summary>
    /// Page of the accounts service on which the user allows WaveMP to act for the account.
    /// </summary>
    public static readonly Uri Authorize = new("https://accounts.spotify.com/authorize");

    /// <summary>
    /// Issues and refreshes tokens.
    /// </summary>
    public static readonly Uri Token = new("https://accounts.spotify.com/api/token");

    /// <summary>
    /// Base address of the Web API; paths are relative to it.
    /// </summary>
    public static readonly Uri Api = new("https://api.spotify.com/v1/");

    /// <summary>
    /// The permissions WaveMP asks for: read the playback and its devices and control them, read the playlists and the
    /// saved songs and albums, and read the subscription of the account (whether it has Premium). Nothing is changed
    /// in the library of the account.
    /// </summary>
    public static readonly IReadOnlyList<string> Scopes =
    [
        "user-read-playback-state",
        "user-modify-playback-state",
        "user-read-currently-playing",
        "playlist-read-private",
        "playlist-read-collaborative",
        "user-library-read",
        "user-read-private",
    ];

    /// <summary>
    /// The path of the redirect address: the callback page of the web app for Spotify. Only the origin of the
    /// redirect address comes from the client (see <see cref="Authorizations.ReturnAddresses"/>).
    /// </summary>
    public const string ReturnPath = "/settings/streaming/spotify";
}
