namespace WaveMP.Service.Policies;

/// <summary>
/// The Content Security Policies of WaveMP. Themes are CSS and pictures from the server itself; the policy of the web
/// app makes sure that neither a theme nor anything else loads styles, pictures, fonts or scripts from elsewhere.
/// </summary>
public static class ContentSecurityPolicies
{
    /// <summary>
    /// Policy of the web app and every other response outside the API:
    /// <list type="bullet">
    /// <item>Scripts only from the server itself; the Cast sender SDK from www.gstatic.com. <c>'unsafe-eval'</c>,
    /// because the Milkdrop presets of the visualizations are compiled to JavaScript functions.</item>
    /// <item>Styles from the server itself and inline, because components set CSS variables in style attributes
    /// (the theme API).</item>
    /// <item>Pictures from the server, as <c>data:</c> (visualizations) and as <c>blob:</c> (covers and avatars the
    /// app loads with its session token); media from the server and as <c>blob:</c> (HLS through Media Source
    /// Extensions); workers from the server (the service worker of the PWA) and as <c>blob:</c> (HLS).</item>
    /// <item>Connections only to the server itself and to the Cast SDK.</item>
    /// <item>The streaming services the profile connects, only through their official ways: the artwork of Spotify
    /// (<see cref="SpotifyArtwork"/>) and of Apple Music (<see cref="AppleArtwork"/>) as pictures, and MusicKit on the
    /// web, the official player of Apple Music, as script from <see cref="MusicKitScript"/> with its connections,
    /// media and sign-in at <see cref="AppleServices"/>. Spotify plays on the devices of the account, never in the
    /// app.</item>
    /// </list>
    /// No <c>frame-ancestors</c>, so WaveMP can still be embedded in a dashboard, and no
    /// <c>upgrade-insecure-requests</c>, so installations without HTTPS in the home network keep working.
    /// </summary>
    public const string WebApp =
        "default-src 'self'; " +
        "script-src 'self' 'unsafe-eval' https://www.gstatic.com " + MusicKitScript + "; " +
        "style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data: blob: " + SpotifyArtwork + " " + AppleArtwork + "; " +
        "font-src 'self'; " +
        "media-src 'self' blob: " + AppleServices + "; " +
        "connect-src 'self' https://www.gstatic.com " + AppleServices + "; " +
        "worker-src 'self' blob:; " +
        "frame-src 'self' " + AppleServices + "; " +
        "manifest-src 'self'; " +
        "object-src 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self'";

    /// <summary>
    /// Servers of the artwork of Spotify (covers of songs, albums and playlists).
    /// </summary>
    public const string SpotifyArtwork = "https://*.scdn.co https://*.spotifycdn.com";

    /// <summary>
    /// Servers of the artwork of Apple Music.
    /// </summary>
    public const string AppleArtwork = "https://*.mzstatic.com";

    /// <summary>
    /// Server of the script of MusicKit on the web.
    /// </summary>
    public const string MusicKitScript = "https://js-cdn.music.apple.com";

    /// <summary>
    /// Servers MusicKit on the web talks to: the Apple Music API, the sign-in, the playback and its media.
    /// </summary>
    public const string AppleServices = "https://*.apple.com";

    /// <summary>
    /// Policy of a file of a theme opened on its own, e.g. an SVG file in a new tab: it may only style itself and
    /// runs nothing. Within the CSS of the web app, a picture never runs scripts anyway.
    /// </summary>
    public const string ThemeFile = "default-src 'none'; style-src 'unsafe-inline'; sandbox";
}
