using WaveMP.Data.Projections;

namespace WaveMP.Core.Radio.Selections;

/// <summary>
/// What a radio is about: weighted artists, related artists, genres, moods, decades and neighbor songs (heard in the
/// same sessions or kept in the same playlists as the seed). It is built from the seed songs of the station, for the
/// personal radio from the history of the profile, and rates how well a song fits (<see cref="Relevance"/>). Every
/// part is scaled so its strongest entry counts 1.
/// </summary>
internal sealed class RadioTaste
{
    private readonly Dictionary<Guid, double> _artists = [];
    private readonly Dictionary<Guid, double> _relatedArtists = [];
    private readonly Dictionary<Guid, double> _genres = [];
    private readonly Dictionary<Guid, double> _moods = [];
    private readonly Dictionary<int, double> _decades = [];
    private readonly Dictionary<Guid, double> _neighbors = [];
    private readonly HashSet<Guid> _playlistNeighbors = [];

    public IReadOnlyDictionary<Guid, double> Artists => _artists;

    public IReadOnlyDictionary<Guid, double> RelatedArtists => _relatedArtists;

    public IReadOnlyDictionary<Guid, double> Genres => _genres;

    public IReadOnlyDictionary<Guid, double> Moods => _moods;

    public IReadOnlyDictionary<int, double> Decades => _decades;

    public IReadOnlyDictionary<Guid, double> Neighbors => _neighbors;

    /// <summary>
    /// Whether nothing was added: every song is as relevant as any other.
    /// </summary>
    public bool IsEmpty => _artists.Count == 0 && _relatedArtists.Count == 0 && _genres.Count == 0
        && _moods.Count == 0 && _decades.Count == 0 && _neighbors.Count == 0;

    /// <summary>
    /// Adds what a song is like with a weight: its artists, genre, mood and decade (the decades next to it half).
    /// </summary>
    public void AddTrack(RadioTrackRow track, double weight)
    {
        if (weight <= 0)
        {
            return;
        }

        foreach (Guid artist in track.ArtistIds.Distinct())
        {
            Add(_artists, artist, weight);
        }

        if (track.GenreId is { } genre)
        {
            Add(_genres, genre, weight);
        }

        if (track.MoodId is { } mood)
        {
            Add(_moods, mood, weight);
        }

        if (track.Year is { } year)
        {
            int decade = RadioRules.DecadeOf(year);
            Add(_decades, decade, weight);
            Add(_decades, decade - 10, weight / 2);
            Add(_decades, decade + 10, weight / 2);
        }
    }

    public void AddArtist(Guid artistId, double weight)
    {
        if (weight > 0)
        {
            Add(_artists, artistId, weight);
        }
    }

    public void AddRelatedArtist(Guid artistId, double weight)
    {
        if (weight > 0)
        {
            Add(_relatedArtists, artistId, weight);
        }
    }

    /// <summary>
    /// Adds a song heard in the same sessions or kept in the same playlists as the seed;
    /// <paramref name="fromPlaylists"/> says whether the playlists weigh more than the sessions for it.
    /// </summary>
    public void AddNeighbor(Guid trackId, double weight, bool fromPlaylists = false)
    {
        if (weight > 0)
        {
            Add(_neighbors, trackId, weight);
            if (fromPlaylists)
            {
                _playlistNeighbors.Add(trackId);
            }
        }
    }

    /// <summary>
    /// Whether a neighbor song comes mainly from the playlists of the profile rather than from its sessions.
    /// </summary>
    public bool IsPlaylistNeighbor(Guid trackId)
    {
        return _playlistNeighbors.Contains(trackId);
    }

    /// <summary>
    /// Scales every part so its strongest entry counts 1. Call once after everything was added.
    /// </summary>
    public void Normalize()
    {
        Scale(_artists);
        Scale(_relatedArtists);
        Scale(_genres);
        Scale(_moods);
        Scale(_decades);
        Scale(_neighbors);
    }

    /// <summary>
    /// The strongest artists, at most <paramref name="count"/>, the strongest first (ties by id).
    /// </summary>
    public IReadOnlyList<Guid> TopArtists(int count)
    {
        return Top(_artists, count);
    }

    /// <summary>
    /// The strongest related artists that are not artists of the taste themselves.
    /// </summary>
    public IReadOnlyList<Guid> TopRelatedArtists(int count)
    {
        return Top(_relatedArtists.Where(entry => !_artists.ContainsKey(entry.Key)), count);
    }

    public IReadOnlyList<Guid> TopGenres(int count)
    {
        return Top(_genres, count);
    }

    public IReadOnlyList<Guid> TopNeighbors(int count)
    {
        return Top(_neighbors, count);
    }

    /// <summary>
    /// How well a song fits the radio: <see cref="RadioRules.BaseRelevance"/> plus the weighted parts it shares with
    /// the taste. The artist part is its strongest artist of the taste, or the share of its strongest related artist.
    /// </summary>
    public double Relevance(RadioTrackRow track)
    {
        return PartsOf(track).Relevance;
    }

    /// <summary>
    /// What a song shares with the taste, each part between 0 and 1 (see <see cref="RadioTasteParts"/>).
    /// </summary>
    public RadioTasteParts PartsOf(RadioTrackRow track)
    {
        double artist = 0;
        double related = 0;
        foreach (Guid id in track.ArtistIds)
        {
            artist = Math.Max(artist, _artists.GetValueOrDefault(id));
            related = Math.Max(related, _relatedArtists.GetValueOrDefault(id));
        }

        return new RadioTasteParts(
            artist,
            related,
            track.GenreId is { } genreId ? _genres.GetValueOrDefault(genreId) : 0,
            track.MoodId is { } moodId ? _moods.GetValueOrDefault(moodId) : 0,
            track.Year is { } year ? _decades.GetValueOrDefault(RadioRules.DecadeOf(year)) : 0,
            _neighbors.GetValueOrDefault(track.TrackId));
    }

    private static void Add<TKey>(Dictionary<TKey, double> values, TKey key, double weight)
        where TKey : notnull
    {
        values[key] = values.GetValueOrDefault(key) + weight;
    }

    private static void Scale<TKey>(Dictionary<TKey, double> values)
        where TKey : notnull
    {
        double max = values.Count == 0 ? 0 : values.Values.Max();
        if (max <= 0)
        {
            return;
        }

        foreach (TKey key in values.Keys.ToList())
        {
            values[key] /= max;
        }
    }

    private static List<Guid> Top(IEnumerable<KeyValuePair<Guid, double>> values, int count)
    {
        return [.. values
            .OrderByDescending(entry => entry.Value)
            .ThenBy(entry => entry.Key)
            .Take(count)
            .Select(entry => entry.Key)];
    }
}

/// <summary>
/// What a song shares with the taste of a radio, each part between 0 and 1 (the strongest entry of the taste counts
/// 1): its strongest artist and related artist, its genre, mood and decade, and how much it is a neighbor (heard in the
/// same sessions or kept in the same playlists as the seed).
/// </summary>
internal readonly record struct RadioTasteParts(
    double Artist,
    double RelatedArtist,
    double Genre,
    double Mood,
    double Decade,
    double Neighbor)
{
    /// <summary>
    /// The weight of the artist: the strongest artist of the taste, or the share of the strongest related artist.
    /// </summary>
    public double ArtistTerm => RadioRules.ArtistWeight * Artist;

    public double RelatedArtistTerm => RadioRules.ArtistWeight * RadioRules.RelatedArtistShare * RelatedArtist;

    public double GenreTerm => RadioRules.GenreWeight * Genre;

    public double NeighborTerm => RadioRules.NeighborWeight * Neighbor;

    /// <summary>
    /// How well the song fits: <see cref="RadioRules.BaseRelevance"/> plus the weighted parts.
    /// </summary>
    public double Relevance => RadioRules.BaseRelevance
        + Math.Max(ArtistTerm, RelatedArtistTerm)
        + GenreTerm
        + (RadioRules.MoodWeight * Mood)
        + (RadioRules.DecadeWeight * Decade)
        + NeighborTerm;
}
