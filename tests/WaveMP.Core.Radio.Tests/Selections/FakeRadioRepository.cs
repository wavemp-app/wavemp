using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Radio.Tests.Selections;

/// <summary>
/// A library and the listening of one profile in memory, with the filters of the real repository: a synthetic history
/// for the tests of the radio.
/// </summary>
internal sealed class FakeRadioRepository : IRadioRepository
{
    public List<Song> Songs { get; } = [];

    public List<RadioPlayRow> Plays { get; } = [];

    public Dictionary<Guid, int> Skips { get; } = [];

    public List<List<Guid>> Playlists { get; } = [];

    public HashSet<Guid> FavoriteArtists { get; } = [];

    /// <summary>
    /// The normalized names of the genres by their id; a genre without name is one WaveMP does not know.
    /// </summary>
    public Dictionary<Guid, string> GenreKeys { get; } = [];

    /// <summary>
    /// A genre with its normalized name.
    /// </summary>
    public Guid Genre(string key)
    {
        var id = Guid.NewGuid();
        GenreKeys[id] = key;
        return id;
    }

    public Song Add(
        Guid artist,
        Guid? genre = null,
        Guid? mood = null,
        int? year = null,
        Guid? album = null,
        bool hasAudio = true)
    {
        Song song = new(Guid.NewGuid(), [artist], album, genre, mood, year, hasAudio);
        Songs.Add(song);
        return song;
    }

    public void Play(Song song, DateTimeOffset at, int times = 1)
    {
        for (int play = 0; play < times; play++)
        {
            Plays.Add(new RadioPlayRow(song.Id, at.AddMinutes(-play * 4)));
        }
    }

    public async Task<string?> FindNameAsync(
        RadioSeedType type,
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await ExistsAsync(type, id, cancellationToken) ? $"{type} {id}" : null;
    }

    public Task<bool> ExistsAsync(RadioSeedType type, Guid id, CancellationToken cancellationToken = default)
    {
        bool exists = type switch
        {
            RadioSeedType.Track => Songs.Any(song => song.Id == id),
            RadioSeedType.Album => Songs.Any(song => song.Album == id),
            RadioSeedType.Artist => Songs.Any(song => song.Artists.Contains(id)),
            RadioSeedType.Genre => Songs.Any(song => song.Genre == id),
            RadioSeedType.Mood => Songs.Any(song => song.Mood == id),
            _ => false,
        };
        return Task.FromResult(exists);
    }

    public Task<IReadOnlyDictionary<Guid, string>> ListGenreKeysAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>(GenreKeys));
    }

    public Task<IReadOnlyList<RadioPlayRow>> ListPlaysAsync(
        Guid userId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<RadioPlayRow>>(
            [.. Plays.OrderByDescending(play => play.PlayedAt).Take(limit)]);
    }

    public Task<IReadOnlyList<RadioTrackRow>> ListTracksAsync(
        Guid userId,
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<RadioTrackRow>>(
            [.. Songs.Where(song => trackIds.Contains(song.Id)).Select(song => song.Row)]);
    }

    public Task<IReadOnlyList<RadioTrackRow>> ListSeedTracksAsync(
        Guid userId,
        RadioSeedType type,
        Guid id,
        int limit,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<Song> songs = type switch
        {
            RadioSeedType.Track => Songs.Where(song => song.Id == id),
            RadioSeedType.Album => Songs.Where(song => song.Album == id),
            RadioSeedType.Artist => Songs.Where(song => song.Artists.Contains(id)),
            RadioSeedType.Genre => Songs.Where(song => song.Genre == id),
            _ => Songs.Where(song => song.Mood == id),
        };
        return Task.FromResult<IReadOnlyList<RadioTrackRow>>([.. songs.Take(limit).Select(song => song.Row)]);
    }

    public Task<IReadOnlyList<RadioTrackRow>> ListCandidatesAsync(
        RadioCandidateQuery query,
        CancellationToken cancellationToken = default)
    {
        IEnumerable<Song> songs = Songs
            .Where(song => !song.IsDisliked)
            .Where(song => song.HasAudio || query.IncludeVideoOnly)
            .Where(song => !query.ExcludedTrackIds.Contains(song.Id))
            .Where(song => query.GenreId is null || song.Genre == query.GenreId)
            .Where(song => query.MoodId is null || song.Mood == query.MoodId)
            .Where(song => query.ArtistIds is null || song.Artists.Any(query.ArtistIds.Contains))
            .Where(song => query.GenreIds is null || (song.Genre is { } genre && query.GenreIds.Contains(genre)))
            .Where(song => query.TrackIds is null || query.TrackIds.Contains(song.Id));
        if (query.PlayedOnly)
        {
            var counts = Plays.GroupBy(play => play.TrackId).ToDictionary(group => group.Key, group => group.Count());
            songs = songs.Where(song => counts.ContainsKey(song.Id)).OrderByDescending(song => counts[song.Id]);
        }

        return Task.FromResult<IReadOnlyList<RadioTrackRow>>([.. songs.Take(query.Limit).Select(song => song.Row)]);
    }

    public Task<IReadOnlyDictionary<Guid, RadioTrackStats>> ListStatsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default)
    {
        Dictionary<Guid, RadioTrackStats> stats = [];
        foreach (Guid id in trackIds.Distinct())
        {
            RadioPlayRow[] plays = [.. Plays.Where(play => play.TrackId == id)];
            int skips = Skips.GetValueOrDefault(id);
            if (plays.Length > 0 || skips > 0)
            {
                stats[id] = new RadioTrackStats(
                    plays.Length,
                    plays.Length == 0 ? null : plays.Max(play => play.PlayedAt),
                    skips);
            }
        }

        return Task.FromResult<IReadOnlyDictionary<Guid, RadioTrackStats>>(stats);
    }

    public Task<IReadOnlyDictionary<Guid, int>> ListPlaylistNeighborsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> seedTrackIds,
        int limit,
        CancellationToken cancellationToken = default)
    {
        Dictionary<Guid, int> neighbors = [];
        foreach (List<Guid> playlist in Playlists.Where(playlist => playlist.Any(seedTrackIds.Contains)))
        {
            foreach (Guid track in playlist.Distinct().Where(track => !seedTrackIds.Contains(track)))
            {
                neighbors[track] = neighbors.GetValueOrDefault(track) + 1;
            }
        }

        return Task.FromResult<IReadOnlyDictionary<Guid, int>>(neighbors);
    }

    public Task<IReadOnlyList<Guid>> ListFavoriteArtistIdsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<Guid>>([.. FavoriteArtists]);
    }

    public Task<RadioStationsRow> ListStationsAsync(
        Guid userId,
        int plays,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new RadioStationsRow([], [], []));
    }

    internal sealed class Song(
        Guid id,
        IReadOnlyList<Guid> artists,
        Guid? album,
        Guid? genre,
        Guid? mood,
        int? year,
        bool hasAudio)
    {
        public Guid Id { get; } = id;

        public IReadOnlyList<Guid> Artists { get; } = artists;

        public Guid? Album { get; } = album;

        public Guid? Genre { get; } = genre;

        public Guid? Mood { get; } = mood;

        public int? Year { get; } = year;

        public bool HasAudio { get; } = hasAudio;

        public bool IsFavorite { get; set; }

        public int Rating { get; set; }

        public bool IsDisliked { get; set; }

        public RadioTrackRow Row =>
            new(Id, Artists, Album, Genre, Mood, Year, HasAudio, IsFavorite, Rating, IsDisliked);
    }
}
