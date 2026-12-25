using WaveMP.Core.Playlists.Imports;

namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// The ratings and plays of the songs of chosen playlists that an import takes over (preview) or took over, as the
/// server counted them. Only songs the library has count, each song of the library once.
/// </summary>
/// <param name="OffersRatings">Whether the server names ratings (see <see cref="MediaServerKinds.OffersRatings"/>).
/// </param>
/// <param name="OffersPlayCounts">Whether the server names plays.</param>
/// <param name="RatingCount">Number of songs of the library that are rated on the server.</param>
/// <param name="NewRatingCount">Number of them the profile has not rated yet: they get (got) the rating of the
/// server; a rating of the profile is never replaced.</param>
/// <param name="PlayedSongCount">Number of songs of the library that the server counts more plays for than earlier
/// imports took over.</param>
/// <param name="PlayCount">Number of plays the import adds (added) for them, so the profile has as many imported plays
/// as the server counts.</param>
public sealed record MediaServerStatistics(
    bool OffersRatings,
    bool OffersPlayCounts,
    int RatingCount,
    int NewRatingCount,
    int PlayedSongCount,
    int PlayCount)
{
    public static MediaServerStatistics None(MediaServerKind kind)
    {
        return new MediaServerStatistics(
            MediaServerKinds.OffersRatings(kind),
            MediaServerKinds.OffersPlayCounts(kind),
            0,
            0,
            0,
            0);
    }
}

/// <summary>
/// The preview of an import of playlists of a media server with the ratings and plays an import of statistics would
/// take over.
/// </summary>
public sealed record MediaServerImportPreview(PlaylistImportPreview Preview, MediaServerStatistics Statistics);

/// <summary>
/// What an import of statistics takes over.
/// </summary>
/// <param name="Ratings">The ratings of the songs the profile has not rated.</param>
/// <param name="PlayCounts">The plays.</param>
public sealed record MediaServerStatisticsParts(bool Ratings, bool PlayCounts);
