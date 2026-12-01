using WaveMP.Core.Radio.Stations;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Radio.Selections;

/// <summary>
/// Chooses the songs of a radio from the library and the listening of the profile, all locally:
/// <list type="number">
/// <item>The taste of the radio (<see cref="RadioTaste"/>): for the personal radio and the radios of a genre or
/// mood the history of the profile (recent plays count more, see <see cref="RadioRules.Decay"/>), its favorites and
/// stars and its favorite artists and albums; for the radio of an artist, an album or a song its songs.</item>
/// <item>Neighbors: songs heard in the same sessions (<see cref="RadioSessions"/>) or kept in the same playlists of the
/// profile as the songs of the taste; their artists are related artists.</item>
/// <item>Feedback during the radio: songs the user skipped or gave the thumbs down make their artists come less often,
/// songs the user marked as favorite make their artists come more often and add to the taste.</item>
/// <item>Candidates: songs of the artists, related artists and genres of the taste, the neighbors, the songs the
/// profile played most and some songs at random; the radio of a genre or mood only takes songs of it. The songs of the
/// radio so far, the excluded songs, songs with the thumbs down and (for the radio of an album) the album itself never
/// come.</item>
/// <item>The draw (<see cref="RadioPicker"/>). If no song is left, the radio goes on with the songs it played longest
/// ago, so it never ends while the library has songs.</item>
/// </list>
/// </summary>
internal sealed class RadioSelector : IRadioSelector
{
    private readonly IRadioRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly Random _random;

    public RadioSelector(IRadioRepository repository, TimeProvider timeProvider)
        : this(repository, timeProvider, Random.Shared)
    {
    }

    internal RadioSelector(IRadioRepository repository, TimeProvider timeProvider, Random random)
    {
        _repository = repository;
        _timeProvider = timeProvider;
        _random = random;
    }

    public async Task<IReadOnlyList<Guid>> SelectAsync(
        RadioRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Count <= 0)
        {
            return [];
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        Guid userId = request.UserId;
        RadioStation station = request.Station;
        IReadOnlyList<RadioPlayRow> plays = await _repository.ListPlaysAsync(
            userId,
            RadioRules.MaxHistoryPlays,
            cancellationToken);

        // The taste and its seed songs with their weights.
        RadioTaste taste = new();
        Dictionary<Guid, double> seeds = [];
        IReadOnlyList<RadioTrackRow> seedTracks = [];
        if (station.Kind is RadioStationKind.Personal or RadioStationKind.Genre or RadioStationKind.Mood)
        {
            await AddHistoryAsync(taste, seeds, userId, plays, now, cancellationToken);
        }
        else
        {
            seedTracks = await _repository.ListSeedTracksAsync(
                userId,
                station.SeedType!.Value,
                station.SeedId!.Value,
                RadioRules.MaxSeedTracks,
                cancellationToken);
            foreach (RadioTrackRow track in seedTracks)
            {
                seeds[track.TrackId] = 1.0;
                taste.AddTrack(track, 1.0);
            }

            if (station.Kind == RadioStationKind.Artist)
            {
                // The artist of the radio leads, also before artists it shares its songs with.
                taste.AddArtist(station.SeedId!.Value, seedTracks.Count + 1.0);
            }
        }

        await AddNeighborsAsync(taste, seeds, userId, plays, cancellationToken);
        Dictionary<Guid, double> feedback = await ApplyFeedbackAsync(taste, request, cancellationToken);
        taste.Normalize();

        // The songs that never come: those of the radio so far, the excluded ones and the album or song of the radio.
        HashSet<Guid> excluded = [.. request.PlayedTrackIds, .. request.ExcludedTrackIds];
        if (station.Kind is RadioStationKind.Album or RadioStationKind.Track)
        {
            excluded.UnionWith(seedTracks.Select(track => track.TrackId));
        }

        IReadOnlyList<Guid> picked = await PickAsync(
            request,
            taste,
            feedback,
            excluded,
            plays,
            now,
            request.Count,
            cancellationToken);
        if (picked.Count > 0 || request.PlayedTrackIds.Count == 0)
        {
            return picked;
        }

        // Every song was played on this radio: it goes on with the older half of them, the newest ones rest longer.
        HashSet<Guid> resting = [.. request.PlayedTrackIds.Skip(request.PlayedTrackIds.Count / 2)];
        resting.UnionWith(request.ExcludedTrackIds);
        if (station.Kind is RadioStationKind.Album or RadioStationKind.Track)
        {
            resting.UnionWith(seedTracks.Select(track => track.TrackId));
        }

        return await PickAsync(request, taste, feedback, resting, plays, now, request.Count, cancellationToken);
    }

    /// <summary>
    /// The history of the profile as taste: every song with the weight of its plays (recent plays count more), its
    /// stars and favorite; the favorite artists of the profile add to the artists.
    /// </summary>
    private async Task AddHistoryAsync(
        RadioTaste taste,
        Dictionary<Guid, double> seeds,
        Guid userId,
        IReadOnlyList<RadioPlayRow> plays,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, double> weights = [];
        foreach (RadioPlayRow play in plays)
        {
            weights[play.TrackId] = weights.GetValueOrDefault(play.TrackId) + RadioRules.Decay(now - play.PlayedAt);
        }

        Guid[] top = [.. weights
            .OrderByDescending(entry => entry.Value)
            .ThenBy(entry => entry.Key)
            .Take(RadioRules.MaxTasteTracks)
            .Select(entry => entry.Key)];
        IReadOnlyList<RadioTrackRow> tracks = await _repository.ListTracksAsync(userId, top, cancellationToken);
        foreach (RadioTrackRow track in tracks.Where(track => !track.IsDisliked))
        {
            double weight = weights[track.TrackId] * RadioRules.WeightOf(track.IsFavorite, track.Rating);
            seeds[track.TrackId] = weight;
            taste.AddTrack(track, weight);
        }

        IReadOnlyList<Guid> favoriteArtists = await _repository.ListFavoriteArtistIdsAsync(userId, cancellationToken);
        double artistWeight = taste.Artists.Count == 0 ? 1.0 : taste.Artists.Values.Max() / 2;
        foreach (Guid artist in favoriteArtists)
        {
            taste.AddArtist(artist, artistWeight);
        }
    }

    /// <summary>
    /// Adds the songs heard in the same sessions or kept in the same playlists as the seed songs, and their artists as
    /// related artists.
    /// </summary>
    private async Task AddNeighborsAsync(
        RadioTaste taste,
        IReadOnlyDictionary<Guid, double> seeds,
        Guid userId,
        IReadOnlyList<RadioPlayRow> plays,
        CancellationToken cancellationToken)
    {
        if (seeds.Count == 0)
        {
            return;
        }

        IReadOnlyDictionary<Guid, double> sessionNeighbors = RadioSessions.Neighbors(
            RadioSessions.Split(plays, RadioRules.SessionGap),
            seeds);
        Guid[] strongest = [.. seeds
            .OrderByDescending(entry => entry.Value)
            .ThenBy(entry => entry.Key)
            .Take(RadioRules.MaxSeedTracks)
            .Select(entry => entry.Key)];
        IReadOnlyDictionary<Guid, int> playlistNeighbors = await _repository.ListPlaylistNeighborsAsync(
            userId,
            strongest,
            RadioRules.MaxNeighborTracks,
            cancellationToken);

        // Both kinds of neighbors count alike: each scaled so its strongest song counts 1.
        Dictionary<Guid, double> neighbors = [];
        double sessionMax = sessionNeighbors.Count == 0 ? 1 : sessionNeighbors.Values.Max();
        foreach ((Guid track, double weight) in sessionNeighbors)
        {
            neighbors[track] = weight / sessionMax;
        }

        double playlistMax = playlistNeighbors.Count == 0 ? 1 : playlistNeighbors.Values.Max();
        foreach ((Guid track, int count) in playlistNeighbors)
        {
            neighbors[track] = neighbors.GetValueOrDefault(track) + (count / playlistMax);
        }

        Guid[] top = [.. neighbors
            .OrderByDescending(entry => entry.Value)
            .ThenBy(entry => entry.Key)
            .Take(RadioRules.MaxNeighborTracks)
            .Select(entry => entry.Key)];
        foreach (Guid track in top)
        {
            taste.AddNeighbor(track, neighbors[track]);
        }

        IReadOnlyList<RadioTrackRow> tracks = await _repository.ListTracksAsync(userId, top, cancellationToken);
        foreach (RadioTrackRow track in tracks)
        {
            foreach (Guid artist in track.ArtistIds.Distinct())
            {
                taste.AddRelatedArtist(artist, neighbors[track.TrackId]);
            }
        }
    }

    /// <summary>
    /// The feedback during the radio: the factor per artist of the songs the user skipped, gave the thumbs down or
    /// marked as favorite; the favorites also add to the taste.
    /// </summary>
    private async Task<Dictionary<Guid, double>> ApplyFeedbackAsync(
        RadioTaste taste,
        RadioRequest request,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, double> factors = [];
        Guid[] heard = [.. request.PlayedTrackIds.Concat(request.SkippedTrackIds).Distinct()];
        if (heard.Length == 0)
        {
            return factors;
        }

        HashSet<Guid> skipped = [.. request.SkippedTrackIds];
        IReadOnlyList<RadioTrackRow> tracks = await _repository.ListTracksAsync(
            request.UserId,
            heard,
            cancellationToken);
        double tasteWeight = taste.Artists.Count == 0 ? 1.0 : taste.Artists.Values.Max() / 2;
        foreach (RadioTrackRow track in tracks)
        {
            if (skipped.Contains(track.TrackId) || track.IsDisliked)
            {
                foreach (Guid artist in track.ArtistIds.Distinct())
                {
                    factors[artist] = Math.Max(
                        RadioRules.MinSessionSkipFactor,
                        factors.GetValueOrDefault(artist, 1.0) * RadioRules.SessionSkipFactor);
                }
            }
            else if (track.IsFavorite)
            {
                taste.AddTrack(track, tasteWeight);
                foreach (Guid artist in track.ArtistIds.Distinct())
                {
                    factors[artist] = factors.GetValueOrDefault(artist, 1.0) * RadioRules.SessionFavoriteFactor;
                }
            }
        }

        return factors;
    }

    private async Task<IReadOnlyList<Guid>> PickAsync(
        RadioRequest request,
        RadioTaste taste,
        IReadOnlyDictionary<Guid, double> feedback,
        IReadOnlySet<Guid> excluded,
        IReadOnlyList<RadioPlayRow> plays,
        DateTimeOffset now,
        int count,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<RadioTrackRow> candidates = await ListCandidatesAsync(
            request,
            taste,
            excluded,
            cancellationToken);
        if (candidates.Count == 0)
        {
            return [];
        }

        IReadOnlyDictionary<Guid, RadioTrackStats> stats = await _repository.ListStatsAsync(
            request.UserId,
            [.. candidates.Select(candidate => candidate.TrackId)],
            cancellationToken);
        DateTimeOffset recent = now - RadioRules.RecentlyPlayedWindow;
        HashSet<Guid> recentlyPlayed = [.. plays.Where(play => play.PlayedAt >= recent).Select(play => play.TrackId)];
        List<RadioCandidate> scored = [.. candidates.Select(track => new RadioCandidate(
            track,
            stats.GetValueOrDefault(track.TrackId) ?? RadioTrackStats.None,
            taste.Relevance(track),
            FeedbackOf(track, feedback),
            recentlyPlayed.Contains(track.TrackId)))];

        // The artists of the last song of the radio, so the first new song takes turns with it.
        IReadOnlyCollection<Guid> previousArtists = request.PlayedTrackIds.Count == 0
            ? []
            : (await _repository.ListTracksAsync(
                request.UserId,
                [request.PlayedTrackIds[^1]],
                cancellationToken)).SelectMany(track => track.ArtistIds).ToList();
        double floor = request.Station.Kind is RadioStationKind.Personal or RadioStationKind.Genre
            or RadioStationKind.Mood
            ? RadioRules.PersonalFamiliarityFloor
            : RadioRules.SeedFamiliarityFloor;
        return RadioPicker.Pick(scored, count, floor, previousArtists, _random);
    }

    /// <summary>
    /// The candidates of the radio from several sources, each song once.
    /// </summary>
    private async Task<IReadOnlyList<RadioTrackRow>> ListCandidatesAsync(
        RadioRequest request,
        RadioTaste taste,
        IReadOnlySet<Guid> excluded,
        CancellationToken cancellationToken)
    {
        RadioStation station = request.Station;
        RadioCandidateQuery basis = new(
            request.UserId,
            RadioRules.MaxRandomCandidates,
            request.IncludeVideoOnly,
            excluded,
            GenreId: station.Kind == RadioStationKind.Genre ? station.SeedId : null,
            MoodId: station.Kind == RadioStationKind.Mood ? station.SeedId : null);
        List<RadioCandidateQuery> queries = [basis];

        Guid[] artists = [.. taste.TopArtists(RadioRules.MaxTasteArtists),
            .. taste.TopRelatedArtists(RadioRules.MaxTasteArtists)];
        if (artists.Length > 0)
        {
            queries.Add(basis with { Limit = RadioRules.MaxArtistCandidates, ArtistIds = artists });
        }

        IReadOnlyList<Guid> genres = taste.TopGenres(RadioRules.MaxTasteGenres);
        if (genres.Count > 0 && station.Kind != RadioStationKind.Genre)
        {
            queries.Add(basis with { Limit = RadioRules.MaxGenreCandidates, GenreIds = genres });
        }

        IReadOnlyList<Guid> neighbors = taste.TopNeighbors(RadioRules.MaxNeighborTracks);
        if (neighbors.Count > 0)
        {
            queries.Add(basis with { Limit = RadioRules.MaxNeighborTracks, TrackIds = neighbors });
        }

        if (station.Kind is RadioStationKind.Personal or RadioStationKind.Genre or RadioStationKind.Mood)
        {
            queries.Add(basis with { Limit = RadioRules.MaxFamiliarCandidates, PlayedOnly = true });
        }

        List<RadioTrackRow> candidates = [];
        foreach (RadioCandidateQuery query in queries)
        {
            candidates.AddRange(await _repository.ListCandidatesAsync(query, cancellationToken));
        }

        return [.. candidates.DistinctBy(candidate => candidate.TrackId)];
    }

    private static double FeedbackOf(RadioTrackRow track, IReadOnlyDictionary<Guid, double> feedback)
    {
        double factor = 1.0;
        foreach (Guid artist in track.ArtistIds.Distinct())
        {
            factor *= feedback.GetValueOrDefault(artist, 1.0);
        }

        return factor;
    }
}
