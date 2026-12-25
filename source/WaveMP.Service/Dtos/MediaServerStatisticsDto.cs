namespace WaveMP.Service.Dtos;

/// <summary>
/// The ratings and plays of the songs of the chosen playlists of a media server that ImportMediaServerStatistics takes
/// over (in a preview) or took over, as the server counted them. Only songs the library has count, each once.
/// </summary>
public sealed class MediaServerStatisticsDto
{
    /// <summary>
    /// Whether the media server names ratings of songs (Plex, Subsonic).
    /// </summary>
    public required bool OffersRatings { get; init; }

    /// <summary>
    /// Whether the media server names plays.
    /// </summary>
    public required bool OffersPlayCounts { get; init; }

    /// <summary>
    /// Number of songs of the library that are rated on the media server.
    /// </summary>
    public required int RatingCount { get; init; }

    /// <summary>
    /// Number of them the profile has not rated yet: they get (got) the rating of the media server. A rating of the
    /// profile is never replaced.
    /// </summary>
    public required int NewRatingCount { get; init; }

    /// <summary>
    /// Number of songs of the library the media server counts more plays for than earlier imports took over.
    /// </summary>
    public required int PlayedSongCount { get; init; }

    /// <summary>
    /// Number of plays the import adds (added) for them, at the time of their last play; imported plays are never
    /// scrobbled.
    /// </summary>
    public required int PlayCount { get; init; }
}
