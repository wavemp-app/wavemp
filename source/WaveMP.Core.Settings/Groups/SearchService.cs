namespace WaveMP.Core.Settings.Groups;

/// <summary>
/// A service on which "Search on ..." searches a song or an album: one of the default services or an own service of
/// the admin (<see cref="Custom"/>). Stored as its name.
/// </summary>
public enum SearchService
{
    YouTube,
    YouTubeMusic,
    AppleMusic,
    AmazonMusic,
    Spotify,
    Deezer,
    Tidal,
    Qobuz,
    Bandcamp,
    MusicBrainz,
    Discogs,

    /// <summary>
    /// An own service of the admin with a name and an address template.
    /// </summary>
    Custom,
}
