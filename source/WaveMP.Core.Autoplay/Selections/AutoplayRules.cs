using WaveMP.Data.Queries;

namespace WaveMP.Core.Autoplay.Selections;

/// <summary>
/// Rules of the choice by artists: how long played songs rest, how much favorites and ratings weigh and how many
/// tracks are considered.
/// </summary>
public static class AutoplayRules
{
    /// <summary>
    /// Songs the user played within this time are chosen only when no other matching song is left.
    /// </summary>
    public static readonly TimeSpan RecentlyPlayedWindow = TimeSpan.FromHours(24);

    /// <summary>
    /// Most songs of the artists of a list that are considered; a random selection if they have more.
    /// </summary>
    public const int MaxArtistCandidates = 2000;

    /// <summary>
    /// Most songs of the same genres and similar decades that are considered; a random selection if there are more.
    /// </summary>
    public const int MaxFallbackCandidates = 500;

    /// <summary>
    /// Years a decade of the list reaches to each side: songs of the decade before and after are similar.
    /// </summary>
    public const int DecadeReach = 10;

    /// <summary>
    /// The weight of a song for the user, the same as in every random selection (see
    /// <see cref="RandomSelection.WeightOf"/>): 4 and 5 stars and favorites come more often, 1 and 2 stars less often.
    /// Songs with the thumbs down of the user are never candidates.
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

    /// <summary>
    /// The decades similar to the years of a list: the decade of each year and the decades next to it.
    /// </summary>
    public static IReadOnlySet<int> SimilarDecades(IEnumerable<int> years)
    {
        HashSet<int> decades = [];
        foreach (int decade in years.Select(DecadeOf))
        {
            for (int offset = -DecadeReach; offset <= DecadeReach; offset += 10)
            {
                decades.Add(decade + offset);
            }
        }

        return decades;
    }
}
