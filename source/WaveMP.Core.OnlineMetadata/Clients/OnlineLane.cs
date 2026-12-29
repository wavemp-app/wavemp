namespace WaveMP.Core.OnlineMetadata.Clients;

/// <summary>
/// Services whose requests are sent strictly one after the other, as their terms ask for (MusicBrainz has its own
/// queue, <see cref="MusicBrainzRequestQueue"/>), some of them with a shortest time between two requests (see
/// <see cref="OnlineLanes.Interval"/>).
/// </summary>
internal enum OnlineLane
{
    /// <summary>
    /// Wikidata, Wikimedia Commons and its pictures.
    /// </summary>
    Wikimedia,

    /// <summary>
    /// fanart.tv and its pictures.
    /// </summary>
    FanartTv,

    /// <summary>
    /// The web service of AcoustID: at most 3 requests per second.
    /// </summary>
    AcoustId,

    /// <summary>
    /// The API of Last.fm: at most 5 requests per second.
    /// </summary>
    LastFm,

    /// <summary>
    /// The API of Discogs: at most 60 requests per minute with a token.
    /// </summary>
    Discogs,
}

/// <summary>
/// The rate limits of the lanes.
/// </summary>
internal static class OnlineLanes
{
    /// <summary>
    /// Shortest time between the starts of two requests of the lane, below the limit of its service.
    /// </summary>
    public static TimeSpan Interval(OnlineLane lane)
    {
        return lane switch
        {
            OnlineLane.AcoustId => TimeSpan.FromMilliseconds(400),
            OnlineLane.LastFm => TimeSpan.FromMilliseconds(250),
            OnlineLane.Discogs => TimeSpan.FromMilliseconds(1100),
            _ => TimeSpan.Zero,
        };
    }
}
