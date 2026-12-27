using WaveMP.Data.Projections;

namespace WaveMP.Core.Radio.Selections;

/// <summary>
/// A song the radio may choose, with everything its chance depends on.
/// </summary>
/// <param name="Track">The song with the favorite and stars of the profile.</param>
/// <param name="Stats">How often the profile played and skipped it.</param>
/// <param name="Relevance">How well it fits the radio (<see cref="RadioTaste.Relevance"/>).</param>
/// <param name="Feedback">The factor of skips and favorites during the radio on its artists; 1 without.</param>
/// <param name="RecentlyPlayed">Whether the profile played it within <see cref="RadioRules.RecentlyPlayedWindow"/>.
/// </param>
/// <param name="Reason">Why the radio would choose it in the main draw.</param>
internal sealed record RadioCandidate(
    RadioTrackRow Track,
    RadioTrackStats Stats,
    double Relevance,
    double Feedback = 1.0,
    bool RecentlyPlayed = false,
    RadioReason Reason = RadioReason.Similar);

/// <summary>
/// Draws the songs of the radio from the candidates, each song at most once:
/// <list type="bullet">
/// <item>The chance of a song is its relevance times its familiarity (songs the profile plays often come more often,
/// see <see cref="RadioRules.Familiarity"/>), its skips (<see cref="RadioRules.SkipFactor"/>), its stars and favorite
/// (<see cref="RadioRules.WeightOf"/>) and the feedback during the radio; a song played recently comes less often.
/// </item>
/// <item>About the discovery share of the songs (<see cref="RadioRules.DiscoveryShare"/> in the personal radio) are
/// drawn among the less known songs, by relevance, skips, stars and feedback only: similar songs the profile hardly
/// knows keep the radio fresh. Such a song comes with the reason <see cref="RadioReason.Discovery"/>, every other one
/// with the reason of its candidate.</item>
/// <item>A song that shares an artist with the song before it comes less often
/// (<see cref="RadioRules.ArtistRepeatFactor"/>), so the artists take turns.</item>
/// </list>
/// The candidates never contain songs with the thumbs down of the profile; songs with the weight 0 are left out.
/// </summary>
internal static class RadioPicker
{
    /// <summary>
    /// The songs drawn with the discovery share of the personal radio, without their reasons.
    /// </summary>
    public static IReadOnlyList<Guid> Pick(
        IReadOnlyList<RadioCandidate> candidates,
        int count,
        double familiarityFloor,
        IReadOnlyCollection<Guid> previousArtists,
        Random random)
    {
        IReadOnlyList<RadioPick> picks = PickWithReasons(
            candidates,
            count,
            familiarityFloor,
            previousArtists,
            random,
            RadioRules.DiscoveryShare);
        return [.. picks.Select(pick => pick.TrackId)];
    }

    /// <summary>
    /// Draws at most <paramref name="count"/> songs, about <paramref name="discoveryShare"/> of them among the less
    /// known ones, each with its reason.
    /// </summary>
    public static IReadOnlyList<RadioPick> PickWithReasons(
        IReadOnlyList<RadioCandidate> candidates,
        int count,
        double familiarityFloor,
        IReadOnlyCollection<Guid> previousArtists,
        Random random,
        double discoveryShare)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        List<Entry> pool = [.. candidates
            .DistinctBy(candidate => candidate.Track.TrackId)
            .Select(candidate => new Entry(candidate, Score(candidate, familiarityFloor), DiscoveryScore(candidate)))
            .Where(entry => entry.Score > 0)];

        List<RadioPick> picked = [];
        HashSet<Guid> lastArtists = [.. previousArtists];
        while (picked.Count < count && pool.Count > 0)
        {
            List<Entry> discovery = [.. pool.Where(entry => entry.Discovery > 0)];
            bool discover = discovery.Count > 0 && random.NextDouble() < discoveryShare;
            Entry chosen = discover
                ? Draw(discovery, entry => entry.Discovery * Spacing(entry.Candidate, lastArtists), random)
                : Draw(pool, entry => entry.Score * Spacing(entry.Candidate, lastArtists), random);
            pool.Remove(chosen);
            picked.Add(new RadioPick(
                chosen.Candidate.Track.TrackId,
                discover ? RadioReason.Discovery : chosen.Candidate.Reason));
            lastArtists = [.. chosen.Candidate.Track.ArtistIds];
        }

        return picked;
    }

    /// <summary>
    /// The weight of a song in the main draw.
    /// </summary>
    public static double Score(RadioCandidate candidate, double familiarityFloor)
    {
        return candidate.Relevance
            * RadioRules.Familiarity(candidate.Stats.Plays, familiarityFloor)
            * Common(candidate);
    }

    /// <summary>
    /// The weight of a song in the draw of less known songs; 0 for a song the profile knows or played recently.
    /// </summary>
    public static double DiscoveryScore(RadioCandidate candidate)
    {
        return candidate.Stats.Plays > RadioRules.DiscoveryMaxPlays || candidate.RecentlyPlayed
            ? 0
            : candidate.Relevance * Common(candidate);
    }

    private static double Common(RadioCandidate candidate)
    {
        return RadioRules.SkipFactor(candidate.Stats.Plays, candidate.Stats.Skips)
            * RadioRules.WeightOf(candidate.Track.IsFavorite, candidate.Track.Rating)
            * candidate.Feedback
            * (candidate.RecentlyPlayed ? RadioRules.RecentlyPlayedFactor : 1.0);
    }

    private static double Spacing(RadioCandidate candidate, IReadOnlySet<Guid> lastArtists)
    {
        return candidate.Track.ArtistIds.Any(lastArtists.Contains) ? RadioRules.ArtistRepeatFactor : 1.0;
    }

    private sealed record Entry(RadioCandidate Candidate, double Score, double Discovery);

    /// <summary>
    /// One of the items, each with the probability of its share of the total weight.
    /// </summary>
    private static T Draw<T>(IReadOnlyList<T> items, Func<T, double> weightOf, Random random)
    {
        double total = items.Sum(weightOf);
        double target = random.NextDouble() * total;
        foreach (T item in items)
        {
            target -= weightOf(item);
            if (target < 0)
            {
                return item;
            }
        }

        // Rounding may leave a tiny rest: the last item.
        return items[^1];
    }
}
