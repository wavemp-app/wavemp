namespace WaveMP.Core.StreamingServices.YouTube;

/// <summary>
/// The official addresses of Google for the import of YouTube playlists: the OAuth 2.0 endpoints of Google (for web
/// server apps) and the YouTube Data API v3.
/// </summary>
public static class YouTubeEndpoints
{
    /// <summary>
    /// Page of Google on which the user allows WaveMP to read the YouTube account.
    /// </summary>
    public static readonly Uri Authorize = new("https://accounts.google.com/o/oauth2/v2/auth");

    /// <summary>
    /// Issues and refreshes tokens.
    /// </summary>
    public static readonly Uri Token = new("https://oauth2.googleapis.com/token");

    /// <summary>
    /// Revokes a token, e.g. when the profile disconnects.
    /// </summary>
    public static readonly Uri Revoke = new("https://oauth2.googleapis.com/revoke");

    /// <summary>
    /// Base address of the YouTube Data API v3; paths are relative to it.
    /// </summary>
    public static readonly Uri Api = new("https://www.googleapis.com/youtube/v3/");

    /// <summary>
    /// The only permission WaveMP asks for: read the YouTube account (its channel, playlists and liked videos).
    /// Nothing is changed at YouTube.
    /// </summary>
    public const string Scope = "https://www.googleapis.com/auth/youtube.readonly";

    /// <summary>
    /// The path of the redirect address: the callback page of the web app for YouTube. Only the origin of the
    /// redirect address comes from the client (see <see cref="Authorizations.ReturnAddresses"/>).
    /// </summary>
    public const string ReturnPath = "/settings/streaming/youtube";
}
