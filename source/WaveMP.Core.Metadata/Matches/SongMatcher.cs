namespace WaveMP.Core.Metadata.Matches;

/// <summary>
/// Decides whether a song of the library is a wanted or imported song: by the normalized title and artist (see
/// <see cref="SongKeys"/>), plus album and duration as far as both know them.
/// <list type="bullet">
/// <item><see cref="SongMatchKind.Exact"/>: the titles agree, an artist agrees, the albums agree (also without
/// additions such as "(Deluxe Edition)") and the durations differ by at most <see cref="DurationTolerance"/>. A song
/// without artist is never exact.</item>
/// <item><see cref="SongMatchKind.Possible"/>: similar, but not certainly the same, e.g. title and artist agree but
/// the album or the duration differ, the titles agree without their additions ("Song (Radio Edit)"), the titles differ
/// slightly or one side knows no artist. The admin decides on these.</item>
/// </list>
/// </summary>
public static class SongMatcher
{
    /// <summary>
    /// Durations that differ by up to this much agree.
    /// </summary>
    public static readonly TimeSpan DurationTolerance = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Durations that differ by this much or more do not agree at all for the score.
    /// </summary>
    internal static readonly TimeSpan DurationNone = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Least similarity of two titles of the same artist, from 0 to 1, for a possible match.
    /// </summary>
    internal const double SimilarTitle = 0.85;

    /// <summary>
    /// Least similarity of two artists of the same title, from 0 to 1, for a possible match.
    /// </summary>
    internal const double SimilarArtist = 0.8;

    internal const double TitleWeight = 40;
    internal const double ArtistWeight = 25;
    internal const double AlbumWeight = 15;
    internal const double DurationWeight = 20;

    public static SongMatch Compare(SongKeys wanted, SongKeys library)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        ArgumentNullException.ThrowIfNull(library);
        if (wanted.Title.Length == 0 || library.Title.Length == 0)
        {
            return SongMatch.None;
        }

        bool sameTitle = wanted.Titles.Overlaps(library.Titles);
        bool sameArtist = wanted.Artists.Overlaps(library.Artists);
        bool knowArtists = wanted.Artists.Count > 0 && library.Artists.Count > 0;
        bool sameAlbum = wanted.Album is null || library.Album is null || AlbumsAgree(wanted, library);
        bool sameDuration = wanted.Duration is not { } left
            || library.Duration is not { } right
            || DurationsAgree(left, right);
        int score = Score(wanted, library, sameTitle, sameArtist);

        if (sameTitle && sameArtist && sameAlbum && sameDuration)
        {
            return new SongMatch(SongMatchKind.Exact, score);
        }

        bool similarTitle = sameTitle
            || BaseTitleOf(wanted) == BaseTitleOf(library)
            || Similarity(wanted.Title, library.Title) >= SimilarTitle;
        bool similarArtist = sameArtist
            || !knowArtists
            || Similarity(wanted.FirstArtist, library.FirstArtist) >= SimilarArtist;
        bool possible = (sameArtist && similarTitle) || (sameTitle && similarArtist);
        // A possible match is never certain, also when all that both sides know agrees.
        return possible ? new SongMatch(SongMatchKind.Possible, Math.Min(score, 99)) : SongMatch.None;
    }

    /// <summary>
    /// Title, artist, album and duration of the two songs side by side, each compared by the same rules as in
    /// <see cref="Compare"/>: <see cref="SongFieldAgreement.Unknown"/> where one of them does not know the value, else
    /// whether it agrees. Clients show this comparison as it is and compare nothing themselves.
    /// </summary>
    public static SongComparison CompareFields(SongKeys wanted, SongKeys library)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        ArgumentNullException.ThrowIfNull(library);
        return new SongComparison(
            AgreementOf(
                wanted.Title.Length > 0 && library.Title.Length > 0,
                () => wanted.Titles.Overlaps(library.Titles)),
            AgreementOf(
                wanted.Artists.Count > 0 && library.Artists.Count > 0,
                () => wanted.Artists.Overlaps(library.Artists)),
            AgreementOf(
                wanted.Album is not null && library.Album is not null,
                () => AlbumsAgree(wanted, library)),
            AgreementOf(
                wanted.Duration is not null && library.Duration is not null,
                () => DurationsAgree(wanted.Duration!.Value, library.Duration!.Value)));
    }

    /// <summary>
    /// The best of the songs of the library for the song: an exact match if there is one (the one whose album agrees,
    /// then the one with the closest duration, then a song with audio, then the first), and the possible matches,
    /// the most similar first, at most <paramref name="maxPossible"/> of them. Without an exact match, the possible
    /// matches are what the admin decides on.
    /// </summary>
    public static SongChoice<T> Best<T>(
        SongKeys wanted,
        IEnumerable<T> songs,
        Func<T, SongKeys> keysOf,
        Func<T, bool> hasAudio,
        int maxPossible = 5)
    {
        ArgumentNullException.ThrowIfNull(songs);
        ArgumentNullException.ThrowIfNull(keysOf);
        ArgumentNullException.ThrowIfNull(hasAudio);
        List<(T Song, SongKeys Keys, SongMatch Match)> compared = [.. songs
            .Select(song => (Song: song, Keys: keysOf(song)))
            .Select(item => (item.Song, item.Keys, Match: Compare(wanted, item.Keys)))
            .Where(item => item.Match.Kind != SongMatchKind.None)];

        List<T> exact = [.. compared
            .Where(item => item.Match.Kind == SongMatchKind.Exact)
            .OrderByDescending(item => wanted.Album is not null && item.Keys.Album == wanted.Album)
            .ThenBy(item => DurationDifference(wanted, item.Keys))
            .ThenByDescending(item => hasAudio(item.Song))
            .Select(item => item.Song)
            .Take(1)];
        if (exact.Count > 0)
        {
            return new SongChoice<T>(true, exact[0], []);
        }

        return new SongChoice<T>(false, default!, [.. compared
            .OrderByDescending(item => item.Match.Score)
            .Take(maxPossible)
            .Select(item => new PossibleSong<T>(item.Song, item.Match.Score))]);
    }

    /// <summary>
    /// Similarity of two normalized names from 0 to 1 by the edit distance of their characters; 0 if one is missing.
    /// </summary>
    internal static double Similarity(string? left, string? right)
    {
        if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right))
        {
            return 0;
        }

        if (left == right)
        {
            return 1;
        }

        int distance = Distance(left, right);
        return Math.Max(0, 1 - ((double)distance / Math.Max(left.Length, right.Length)));
    }

    private static SongFieldAgreement AgreementOf(bool known, Func<bool> agrees)
    {
        if (!known)
        {
            return SongFieldAgreement.Unknown;
        }

        return agrees() ? SongFieldAgreement.Same : SongFieldAgreement.Different;
    }

    private static bool AlbumsAgree(SongKeys wanted, SongKeys library)
    {
        return wanted.Album == library.Album || wanted.BaseAlbum == library.BaseAlbum;
    }

    private static bool DurationsAgree(TimeSpan left, TimeSpan right)
    {
        return (left - right).Duration() <= DurationTolerance;
    }

    private static string BaseTitleOf(SongKeys song)
    {
        return song.BaseTitle ?? song.Title;
    }

    private static TimeSpan DurationDifference(SongKeys wanted, SongKeys library)
    {
        return wanted.Duration is { } left && library.Duration is { } right
            ? (left - right).Duration()
            : TimeSpan.MaxValue;
    }

    private static int Score(SongKeys wanted, SongKeys library, bool sameTitle, bool sameArtist)
    {
        List<(double Weight, double Value)> parts =
        [
            (TitleWeight, sameTitle ? 1 : Math.Max(
                Similarity(wanted.Title, library.Title),
                BaseTitleOf(wanted) == BaseTitleOf(library) ? 0.9 : 0)),
        ];
        if (wanted.Artists.Count > 0 && library.Artists.Count > 0)
        {
            parts.Add((ArtistWeight, sameArtist ? 1 : Similarity(wanted.FirstArtist, library.FirstArtist)));
        }

        if (wanted.Album is not null && library.Album is not null)
        {
            parts.Add((AlbumWeight, wanted.Album == library.Album || wanted.BaseAlbum == library.BaseAlbum
                ? 1
                : Similarity(wanted.Album, library.Album)));
        }

        if (wanted.Duration is { } left && library.Duration is { } right)
        {
            parts.Add((DurationWeight, DurationSimilarity((left - right).Duration())));
        }

        double weights = parts.Sum(part => part.Weight);
        return (int)Math.Round(
            100 * parts.Sum(part => part.Weight * part.Value) / weights,
            MidpointRounding.AwayFromZero);
    }

    private static double DurationSimilarity(TimeSpan difference)
    {
        if (difference <= DurationTolerance)
        {
            return 1;
        }

        return difference >= DurationNone
            ? 0
            : 1 - ((difference - DurationTolerance) / (DurationNone - DurationTolerance));
    }

    /// <summary>
    /// The Levenshtein distance of two texts.
    /// </summary>
    private static int Distance(string a, string b)
    {
        int[] previous = new int[b.Length + 1];
        int[] current = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (int i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }
}
