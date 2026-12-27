namespace WaveMP.Core.Radio.Genres;

/// <summary>
/// The genres a radio starts from and how far every other genre is from them (see <see cref="GenreFamilies"/>). The
/// genres of the seed are those of at least <see cref="MinShare"/> of its songs with a genre, always the most common
/// one, so a single mistagged song does not count. A genre is the same as one of them, close to one of them, or far
/// from all of them; a song without genre or of a genre WaveMP does not know is unknown. Without any genre WaveMP knows
/// among them the neighborhood is open: it cannot tell close from far.
/// </summary>
internal sealed class GenreNeighborhood
{
    /// <summary>
    /// Least share of the songs of the seed with a genre that makes it a genre of the seed.
    /// </summary>
    public const double MinShare = 0.1;

    private readonly HashSet<string> _genres;
    private readonly string[] _known;

    private GenreNeighborhood(HashSet<string> genres)
    {
        _genres = genres;
        _known = [.. genres.Where(GenreFamilies.IsKnown)];
    }

    /// <summary>
    /// A neighborhood without genres: every genre is unknown.
    /// </summary>
    public static GenreNeighborhood Open { get; } = new([]);

    /// <summary>
    /// The genres of the seed, by their normalized names.
    /// </summary>
    public IReadOnlySet<string> Genres => _genres;

    /// <summary>
    /// Whether no genre of the seed is known, so close and far cannot be told apart.
    /// </summary>
    public bool IsOpen => _known.Length == 0;

    /// <summary>
    /// The neighborhood of the genres of the songs of a seed (normalized names, <c>null</c> for a song without genre).
    /// </summary>
    public static GenreNeighborhood Of(IEnumerable<string?> songGenres)
    {
        Dictionary<string, int> counts = new(StringComparer.Ordinal);
        foreach (string? genre in songGenres)
        {
            if (!string.IsNullOrEmpty(genre))
            {
                counts[genre] = counts.GetValueOrDefault(genre) + 1;
            }
        }

        if (counts.Count == 0)
        {
            return Open;
        }

        double total = counts.Values.Sum();
        int most = counts.Values.Max();
        return new GenreNeighborhood(
            [.. counts
                .Where(entry => entry.Value == most || entry.Value / total >= MinShare)
                .Select(entry => entry.Key)]);
    }

    /// <summary>
    /// How far a genre (its normalized name, <c>null</c> without genre) is from the genres of the seed.
    /// </summary>
    public GenreDistance DistanceOf(string? genre)
    {
        if (string.IsNullOrEmpty(genre))
        {
            return GenreDistance.Unknown;
        }

        if (_genres.Contains(genre))
        {
            return GenreDistance.Same;
        }

        if (IsOpen || !GenreFamilies.IsKnown(genre))
        {
            return GenreDistance.Unknown;
        }

        return _known.Any(seed => GenreFamilies.Between(seed, genre) == GenreDistance.Close)
            ? GenreDistance.Close
            : GenreDistance.Far;
    }
}
