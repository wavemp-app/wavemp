using WaveMP.Data.Queries;

namespace WaveMP.Core.Radio.Selections;

/// <summary>
/// The rules of the radio: how much what weighs, how the history of the profile counts and how many songs are
/// considered. Every value is local to the library and the history of the profile; nothing comes from online services.
/// </summary>
public static class RadioRules
{
    /// <summary>
    /// Plays further apart than this belong to different listening sessions.
    /// </summary>
    public static readonly TimeSpan SessionGap = TimeSpan.FromMinutes(30);

    /// <summary>
    /// A play counts half as much for the taste of the profile after this time, a quarter after twice the time.
    /// </summary>
    public static readonly TimeSpan HistoryHalfLife = TimeSpan.FromDays(90);

    /// <summary>
    /// Songs the profile played within this time (outside the radio) rest: they come less often (see
    /// <see cref="RecentlyPlayedFactor"/>).
    /// </summary>
    public static readonly TimeSpan RecentlyPlayedWindow = TimeSpan.FromHours(24);

    /// <summary>
    /// Factor of a song played within <see cref="RecentlyPlayedWindow"/>.
    /// </summary>
    public const double RecentlyPlayedFactor = 0.2;

    /// <summary>
    /// Newest plays of the profile the radio reads.
    /// </summary>
    public const int MaxHistoryPlays = 5000;

    /// <summary>
    /// Songs of the history that shape the taste of the profile, those with the most (recent) plays.
    /// </summary>
    public const int MaxTasteTracks = 500;

    /// <summary>
    /// Songs of an artist or an album a radio starts from.
    /// </summary>
    public const int MaxSeedTracks = 200;

    /// <summary>
    /// Songs heard in the same sessions or kept in the same playlists as the seed that are considered.
    /// </summary>
    public const int MaxNeighborTracks = 300;

    /// <summary>
    /// Artists of the taste whose songs are considered, the strongest first; the same for related artists.
    /// </summary>
    public const int MaxTasteArtists = 30;

    /// <summary>
    /// Genres of the taste whose songs are considered, the strongest first.
    /// </summary>
    public const int MaxTasteGenres = 5;

    /// <summary>
    /// Most songs of the artists of the taste that are considered; a random selection if they have more.
    /// </summary>
    public const int MaxArtistCandidates = 1500;

    /// <summary>
    /// Most songs of the genres of the taste that are considered.
    /// </summary>
    public const int MaxGenreCandidates = 800;

    /// <summary>
    /// Most songs the profile played most that are considered.
    /// </summary>
    public const int MaxFamiliarCandidates = 800;

    /// <summary>
    /// Further songs of the library (of the genre or mood of the station) at random, so a profile without history and
    /// songs nobody played yet have a chance as well.
    /// </summary>
    public const int MaxRandomCandidates = 500;

    /// <summary>
    /// Share of the songs drawn among the songs the profile played at most <see cref="DiscoveryMaxPlays"/> times: the
    /// less known but similar songs that keep the radio fresh.
    /// </summary>
    public const double DiscoveryShare = 0.2;

    /// <summary>
    /// The discovery share of the radio of an artist, an album or a song, smaller than in the personal radio: these
    /// radios are about their seed, and their less known songs come from close genres as well.
    /// </summary>
    public const double SeedDiscoveryShare = 0.1;

    /// <summary>
    /// Most share of songs of unknown genre (no genre, a placeholder genre such as "Music", or a genre WaveMP does not
    /// know) in the radio of an artist, an album or a song. They only come when no song of the same or a close genre
    /// is left, and at most one per request of ten songs.
    /// </summary>
    public const double UnknownGenreMaxShare = 0.1;

    /// <summary>
    /// The genre part of a song of a close genre in the radio of an artist, an album or a song; a song of the same
    /// genre counts 1.
    /// </summary>
    public const double CloseGenreShare = 0.5;

    /// <summary>
    /// Plays from which a song of the personal radio counts as one the profile plays most
    /// (<see cref="RadioReason.OftenPlayed"/>).
    /// </summary>
    public const int OftenPlayedMinPlays = 5;

    /// <summary>
    /// Plays up to which a song counts as less known.
    /// </summary>
    public const int DiscoveryMaxPlays = 1;

    /// <summary>
    /// Relevance every candidate has, also without anything in common with the taste.
    /// </summary>
    public const double BaseRelevance = 0.05;

    /// <summary>
    /// Weight of an artist of the taste (the strongest artist counts 1).
    /// </summary>
    public const double ArtistWeight = 1.0;

    /// <summary>
    /// Share of the weight of an artist that a related artist gets: one heard in the same sessions or kept in the same
    /// playlists as the seed.
    /// </summary>
    public const double RelatedArtistShare = 0.5;

    /// <summary>
    /// Weight of a genre of the taste.
    /// </summary>
    public const double GenreWeight = 0.5;

    /// <summary>
    /// Weight of a mood of the taste.
    /// </summary>
    public const double MoodWeight = 0.3;

    /// <summary>
    /// Weight of a decade of the taste; the decades next to it count half.
    /// </summary>
    public const double DecadeWeight = 0.2;

    /// <summary>
    /// Weight of a song heard in the same sessions or kept in the same playlists as the seed.
    /// </summary>
    public const double NeighborWeight = 0.8;

    /// <summary>
    /// Lowest familiarity of a song in the personal radio and the radios of a genre or mood: a song the profile never
    /// played comes this much as often as one it plays often.
    /// </summary>
    public const double PersonalFamiliarityFloor = 0.35;

    /// <summary>
    /// Lowest familiarity in the radio of an artist, an album or a song, which is about the seed more than about the
    /// habits of the profile.
    /// </summary>
    public const double SeedFamiliarityFloor = 0.7;

    /// <summary>
    /// Factor on the songs of an artist for every song of the artist the user skipped (or gave the thumbs down) during
    /// the radio.
    /// </summary>
    public const double SessionSkipFactor = 0.5;

    /// <summary>
    /// Lowest factor skips during the radio leave on an artist.
    /// </summary>
    public const double MinSessionSkipFactor = 0.125;

    /// <summary>
    /// Factor on the songs of an artist of a song the user marked as favorite during the radio.
    /// </summary>
    public const double SessionFavoriteFactor = 1.5;

    /// <summary>
    /// Factor on a song that shares an artist with the song before it, so the artists take turns.
    /// </summary>
    public const double ArtistRepeatFactor = 0.25;

    /// <summary>
    /// How well the profile knows a song by its plays: from <paramref name="floor"/> for a song never played up to 1
    /// for a song played often.
    /// </summary>
    public static double Familiarity(int plays, double floor)
    {
        return floor + ((1 - floor) * (1 - Math.Exp(-Math.Max(0, plays) / 3.0)));
    }

    /// <summary>
    /// The factor of the skips of a song: 1 without skips, lower the more often the profile skipped it compared to how
    /// often it listened to it.
    /// </summary>
    public static double SkipFactor(int plays, int skips)
    {
        double listened = Math.Max(0, plays) + 1.0;
        return listened / (listened + Math.Max(0, skips));
    }

    /// <summary>
    /// How much a play counts for the taste after <paramref name="age"/>; 1 for a play right now.
    /// </summary>
    public static double Decay(TimeSpan age)
    {
        return age <= TimeSpan.Zero ? 1.0 : Math.Pow(0.5, age / HistoryHalfLife);
    }

    /// <summary>
    /// The weight of the stars and the favorite of a song, as in every random selection
    /// (<see cref="RandomSelection.WeightOf"/>).
    /// </summary>
    public static double WeightOf(bool isFavorite, int rating)
    {
        return RandomSelection.WeightOf(isFavorite, rating);
    }

    /// <summary>
    /// The first year of the decade of a year, e.g. 1990 for 1997.
    /// </summary>
    public static int DecadeOf(int year)
    {
        return (int)Math.Floor(year / 10.0) * 10;
    }
}
