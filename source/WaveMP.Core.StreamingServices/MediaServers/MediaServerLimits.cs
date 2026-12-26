namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// The limits of reading media servers.
/// </summary>
internal static class MediaServerLimits
{
    /// <summary>
    /// The most entries (songs, videos and other items) of a playlist that are read, page by page, as many as the
    /// songs of the largest import; a playlist with more counts as too large, so a server that never ends its pages
    /// cannot keep a request going.
    /// </summary>
    public const int MaxPlaylistEntries = 100_000;
}
