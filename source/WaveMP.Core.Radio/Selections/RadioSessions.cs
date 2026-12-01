using WaveMP.Data.Projections;

namespace WaveMP.Core.Radio.Selections;

/// <summary>
/// The listening sessions of a profile: plays without a pause longer than <see cref="RadioRules.SessionGap"/> between
/// them. Songs heard in the same session as the seed of a radio are its neighbors.
/// </summary>
internal static class RadioSessions
{
    /// <summary>
    /// The sessions of the plays (in any order), each with its songs in the order they played; the oldest session
    /// first.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<Guid>> Split(IEnumerable<RadioPlayRow> plays, TimeSpan gap)
    {
        List<IReadOnlyList<Guid>> sessions = [];
        List<Guid> current = [];
        DateTimeOffset? last = null;
        foreach (RadioPlayRow play in plays.OrderBy(play => play.PlayedAt))
        {
            if (last is { } previous && play.PlayedAt - previous > gap && current.Count > 0)
            {
                sessions.Add(current);
                current = [];
            }

            current.Add(play.TrackId);
            last = play.PlayedAt;
        }

        if (current.Count > 0)
        {
            sessions.Add(current);
        }

        return sessions;
    }

    /// <summary>
    /// The songs heard in the same sessions as the seed songs, each with the weight of the seed songs of those
    /// sessions; a session counts once per seed song, and the seed songs themselves are left out.
    /// </summary>
    public static IReadOnlyDictionary<Guid, double> Neighbors(
        IReadOnlyList<IReadOnlyList<Guid>> sessions,
        IReadOnlyDictionary<Guid, double> seedWeights)
    {
        Dictionary<Guid, double> neighbors = [];
        foreach (IReadOnlyList<Guid> session in sessions)
        {
            double weight = session.Distinct().Sum(track => seedWeights.GetValueOrDefault(track));
            if (weight <= 0)
            {
                continue;
            }

            foreach (Guid track in session.Distinct().Where(track => !seedWeights.ContainsKey(track)))
            {
                neighbors[track] = neighbors.GetValueOrDefault(track) + weight;
            }
        }

        return neighbors;
    }
}
