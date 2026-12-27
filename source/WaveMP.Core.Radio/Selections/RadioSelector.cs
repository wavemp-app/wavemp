using WaveMP.Core.Radio.Genres;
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
/// <item>The radio of an artist, an album or a song stays close to its seed (see <see cref="GenreNeighborhood"/>):
/// songs of the artists of the seed and songs of the same or a close genre are its songs; songs of far genres never
/// come, also not as neighbors, related artists or discoveries; songs of unknown genre only once no closer song is
/// left, and at most <see cref="RadioRules.UnknownGenreMaxShare"/> of the radio. Neighbors and related artists only
/// strengthen its songs. If WaveMP knows no genre of the seed, every genre counts alike.</item>
/// <item>The draw (<see cref="RadioPicker"/>), each song with the reason that weighed most for it
/// (<see cref="RadioReason"/>). If no song is left, the radio goes on with the songs it played longest ago, so it
/// never ends while the library has songs that fit.</item>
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

    public async Task<IReadOnlyList<RadioPick>> SelectAsync(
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
        IReadOnlyList<RadioTrackRow> heard = await _repository.ListTracksAsync(
            userId,
            [.. request.PlayedTrackIds.Concat(request.SkippedTrackIds).Distinct()],
            cancellationToken);
        Dictionary<Guid, double> feedback = ApplyFeedback(taste, request, heard);
        taste.Normalize();

        // The songs that never come: those of the radio so far, the excluded ones and the album or song of the radio.
        HashSet<Guid> excluded = [.. request.PlayedTrackIds, .. request.ExcludedTrackIds];
        HashSet<Guid> resting = [.. request.PlayedTrackIds.Skip(request.PlayedTrackIds.Count / 2)];
        resting.UnionWith(request.ExcludedTrackIds);
        if (station.Kind is RadioStationKind.Album or RadioStationKind.Track)
        {
            excluded.UnionWith(seedTracks.Select(track => track.TrackId));
            resting.UnionWith(seedTracks.Select(track => track.TrackId));
        }

        RadioDraw draw = new(request, taste, feedback, plays, now);
        if (station.Kind is RadioStationKind.Personal or RadioStationKind.Genre or RadioStationKind.Mood)
        {
            IReadOnlyList<RadioPick> picked = await PickAsync(draw, excluded, request.Count, cancellationToken);
            if (picked.Count > 0 || request.PlayedTrackIds.Count == 0)
            {
                return picked;
            }

            // Every song was played on this radio: it goes on with the older half of them, the newest ones rest
            // longer.
            return Replayed(request, await PickAsync(draw, resting, request.Count, cancellationToken));
        }

        SeedScope scope = await ScopeAsync(station, seedTracks, cancellationToken);
        return await PickSeededAsync(draw with { Scope = scope }, excluded, resting, heard, cancellationToken);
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
        Dictionary<Guid, double> sessions = [];
        double sessionMax = sessionNeighbors.Count == 0 ? 1 : sessionNeighbors.Values.Max();
        foreach ((Guid track, double weight) in sessionNeighbors)
        {
            sessions[track] = weight / sessionMax;
        }

        Dictionary<Guid, double> playlists = [];
        double playlistMax = playlistNeighbors.Count == 0 ? 1 : playlistNeighbors.Values.Max();
        foreach ((Guid track, int count) in playlistNeighbors)
        {
            playlists[track] = count / playlistMax;
        }

        Dictionary<Guid, double> neighbors = new(sessions);
        foreach ((Guid track, double weight) in playlists)
        {
            neighbors[track] = neighbors.GetValueOrDefault(track) + weight;
        }

        Guid[] top = [.. neighbors
            .OrderByDescending(entry => entry.Value)
            .ThenBy(entry => entry.Key)
            .Take(RadioRules.MaxNeighborTracks)
            .Select(entry => entry.Key)];
        foreach (Guid track in top)
        {
            taste.AddNeighbor(
                track,
                neighbors[track],
                playlists.GetValueOrDefault(track) > sessions.GetValueOrDefault(track));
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
    private static Dictionary<Guid, double> ApplyFeedback(
        RadioTaste taste,
        RadioRequest request,
        IReadOnlyList<RadioTrackRow> heard)
    {
        Dictionary<Guid, double> factors = [];
        if (heard.Count == 0)
        {
            return factors;
        }

        HashSet<Guid> skipped = [.. request.SkippedTrackIds];
        double tasteWeight = taste.Artists.Count == 0 ? 1.0 : taste.Artists.Values.Max() / 2;
        foreach (RadioTrackRow track in heard)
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

    /// <summary>
    /// The genres and artists the radio of an artist, an album or a song stays close to.
    /// </summary>
    private async Task<SeedScope> ScopeAsync(
        RadioStation station,
        IReadOnlyList<RadioTrackRow> seedTracks,
        CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, string> genreKeys = await _repository.ListGenreKeysAsync(cancellationToken);
        var neighborhood = GenreNeighborhood.Of(seedTracks.Select(track => KeyOf(track, genreKeys)));
        HashSet<Guid> artists = station.Kind == RadioStationKind.Artist
            ? [station.SeedId!.Value]
            : [.. seedTracks.SelectMany(track => track.ArtistIds)];
        return new SeedScope(neighborhood, genreKeys, artists);
    }

    /// <summary>
    /// The draw of the personal radio and the radios of a genre or mood.
    /// </summary>
    private async Task<IReadOnlyList<RadioPick>> PickAsync(
        RadioDraw draw,
        IReadOnlySet<Guid> excluded,
        int count,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<RadioCandidate> scored = await ScoreAsync(
            draw,
            await ListCandidatesAsync(draw, excluded, cancellationToken),
            cancellationToken);
        if (scored.Count == 0)
        {
            return [];
        }

        double floor = draw.Request.Station.Kind is RadioStationKind.Personal or RadioStationKind.Genre
            or RadioStationKind.Mood
            ? RadioRules.PersonalFamiliarityFloor
            : RadioRules.SeedFamiliarityFloor;
        return RadioPicker.PickWithReasons(
            scored,
            count,
            floor,
            await PreviousArtistsAsync(draw.Request, cancellationToken),
            _random,
            RadioRules.DiscoveryShare);
    }

    /// <summary>
    /// The draw of the radio of an artist, an album or a song: first its new songs (the artists of the seed, the same
    /// and close genres), then, if they do not fill the request, a few songs of unknown genre and the songs it played
    /// longest ago; never a song of a far genre.
    /// </summary>
    private async Task<IReadOnlyList<RadioPick>> PickSeededAsync(
        RadioDraw draw,
        IReadOnlySet<Guid> excluded,
        IReadOnlySet<Guid> resting,
        IReadOnlyList<RadioTrackRow> heard,
        CancellationToken cancellationToken)
    {
        RadioRequest request = draw.Request;
        SeedScope scope = draw.Scope!;
        int count = request.Count;
        IReadOnlyList<RadioCandidate> scored = await ScoreAsync(
            draw,
            await ListCandidatesAsync(draw, excluded, cancellationToken),
            cancellationToken);
        var rows = scored.ToDictionary(
            candidate => candidate.Track.TrackId,
            candidate => candidate.Track);
        IReadOnlyCollection<Guid> previous = await PreviousArtistsAsync(request, cancellationToken);

        List<RadioPick> picked = [.. RadioPicker.PickWithReasons(
            [.. scored.Where(candidate => scope.TierOf(candidate.Track) == RadioTier.Main)],
            count,
            RadioRules.SeedFamiliarityFloor,
            previous,
            _random,
            RadioRules.SeedDiscoveryShare)];
        if (picked.Count >= count)
        {
            return picked;
        }

        // No closer song is left: a few songs of unknown genre, within their share of the whole radio.
        HashSet<Guid> unknownHeard =
            [.. heard.Where(track => scope.TierOf(track) == RadioTier.Fallback).Select(track => track.TrackId)];
        int playedUnknown = request.PlayedTrackIds.Count(unknownHeard.Contains);
        int slots = Math.Min(
            (int)Math.Floor((request.PlayedTrackIds.Count + count) * RadioRules.UnknownGenreMaxShare) - playedUnknown,
            Math.Max(1, (int)Math.Floor(count * RadioRules.UnknownGenreMaxShare)));
        if (slots <= 0 && picked.Count == 0 && playedUnknown == 0)
        {
            // A small request with nothing closer at all still gets one song, so the radio does not end.
            slots = 1;
        }

        IReadOnlyList<RadioPick> unknown = slots <= 0
            ? []
            : RadioPicker.PickWithReasons(
                [.. scored
                    .Where(candidate => scope.TierOf(candidate.Track) == RadioTier.Fallback)
                    .Select(candidate => candidate with { Reason = RadioReason.NoCloserSongs })],
                Math.Min(slots, count - picked.Count),
                RadioRules.SeedFamiliarityFloor,
                LastArtists(picked, rows, previous),
                _random,
                0);

        // The rest of the request: the songs of the radio it played longest ago, the newest ones rest longer.
        IReadOnlyList<RadioPick> replayed = [];
        int rest = count - picked.Count - unknown.Count;
        if (rest > 0 && request.PlayedTrackIds.Count > 0)
        {
            HashSet<Guid> skip = [.. resting, .. picked.Select(pick => pick.TrackId)];
            IReadOnlyList<RadioCandidate> again = await ScoreAsync(
                draw,
                await ListCandidatesAsync(draw, skip, cancellationToken),
                cancellationToken);
            foreach (RadioCandidate candidate in again)
            {
                rows.TryAdd(candidate.Track.TrackId, candidate.Track);
            }

            replayed = Replayed(request, RadioPicker.PickWithReasons(
                [.. again.Where(candidate => scope.TierOf(candidate.Track) == RadioTier.Main)],
                rest,
                RadioRules.SeedFamiliarityFloor,
                LastArtists(picked, rows, previous),
                _random,
                RadioRules.SeedDiscoveryShare));
            if (picked.Count == 0 && unknown.Count == 0 && replayed.Count == 0)
            {
                // Nothing close is left at all: the songs of unknown genre it played longest ago.
                replayed = Replayed(request, RadioPicker.PickWithReasons(
                    [.. again.Where(candidate => scope.TierOf(candidate.Track) == RadioTier.Fallback)],
                    count,
                    RadioRules.SeedFamiliarityFloor,
                    previous,
                    _random,
                    0));
            }
        }

        picked.AddRange(Spread(replayed, unknown));
        return picked;
    }

    /// <summary>
    /// The candidates with their chance and reason.
    /// </summary>
    private async Task<IReadOnlyList<RadioCandidate>> ScoreAsync(
        RadioDraw draw,
        IReadOnlyList<RadioTrackRow> candidates,
        CancellationToken cancellationToken)
    {
        if (candidates.Count == 0)
        {
            return [];
        }

        IReadOnlyDictionary<Guid, RadioTrackStats> stats = await _repository.ListStatsAsync(
            draw.Request.UserId,
            [.. candidates.Select(candidate => candidate.TrackId)],
            cancellationToken);
        DateTimeOffset recent = draw.Now - RadioRules.RecentlyPlayedWindow;
        HashSet<Guid> recentlyPlayed =
            [.. draw.Plays.Where(play => play.PlayedAt >= recent).Select(play => play.TrackId)];
        List<RadioCandidate> scored = [];
        foreach (RadioTrackRow track in candidates)
        {
            RadioTrackStats trackStats = stats.GetValueOrDefault(track.TrackId) ?? RadioTrackStats.None;
            RadioTasteParts parts = draw.Taste.PartsOf(track);
            RadioReason reason;
            if (draw.Scope is { } scope)
            {
                RadioTier tier = scope.TierOf(track);
                if (tier == RadioTier.Never)
                {
                    continue;
                }

                GenreDistance distance = scope.DistanceOf(track);
                parts = scope.Neighborhood.IsOpen
                    ? parts
                    : parts with { Genre = GenrePartOf(distance) };
                if (tier != RadioTier.Main)
                {
                    // Neighbors and related artists only strengthen songs that are close already.
                    parts = parts with { RelatedArtist = 0, Neighbor = 0 };
                }

                reason = SeededReason(draw.Taste, track, parts, distance);
            }
            else
            {
                reason = draw.Request.Station.Kind switch
                {
                    RadioStationKind.Genre => RadioReason.SameGenre,
                    RadioStationKind.Mood => RadioReason.SameMood,
                    _ => PersonalReason(draw.Taste, track, parts, trackStats),
                };
            }

            scored.Add(new RadioCandidate(
                track,
                trackStats,
                parts.Relevance,
                FeedbackOf(track, draw.Feedback),
                recentlyPlayed.Contains(track.TrackId),
                reason));
        }

        return scored;
    }

    /// <summary>
    /// The candidates of the radio from several sources, each song once.
    /// </summary>
    private async Task<IReadOnlyList<RadioTrackRow>> ListCandidatesAsync(
        RadioDraw draw,
        IReadOnlySet<Guid> excluded,
        CancellationToken cancellationToken)
    {
        RadioRequest request = draw.Request;
        RadioTaste taste = draw.Taste;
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

        // The radio of an artist, an album or a song takes the songs of the same and of close genres.
        IReadOnlyList<Guid> genres = draw.Scope is { Neighborhood.IsOpen: false } scope
            ? scope.CloseGenreIds()
            : taste.TopGenres(RadioRules.MaxTasteGenres);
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

    /// <summary>
    /// The artists of the last song of the radio, so the first new song takes turns with it.
    /// </summary>
    private async Task<IReadOnlyCollection<Guid>> PreviousArtistsAsync(
        RadioRequest request,
        CancellationToken cancellationToken)
    {
        return request.PlayedTrackIds.Count == 0
            ? []
            : (await _repository.ListTracksAsync(
                request.UserId,
                [request.PlayedTrackIds[^1]],
                cancellationToken)).SelectMany(track => track.ArtistIds).ToList();
    }

    /// <summary>
    /// Why the personal radio chose a song: its neighbors if they weigh more than its artist, a song the profile
    /// plays most, otherwise the taste of the profile.
    /// </summary>
    private static RadioReason PersonalReason(
        RadioTaste taste,
        RadioTrackRow track,
        RadioTasteParts parts,
        RadioTrackStats stats)
    {
        if (parts.NeighborTerm > 0 && parts.NeighborTerm > Math.Max(parts.ArtistTerm, parts.RelatedArtistTerm))
        {
            return NeighborReason(taste, track);
        }

        return stats.Plays >= RadioRules.OftenPlayedMinPlays ? RadioReason.OftenPlayed : RadioReason.YourTaste;
    }

    /// <summary>
    /// Why the radio of an artist, an album or a song chose a song: what of its artist, related artist, neighbors
    /// and genre weighs most.
    /// </summary>
    private static RadioReason SeededReason(
        RadioTaste taste,
        RadioTrackRow track,
        RadioTasteParts parts,
        GenreDistance distance)
    {
        (double Weight, RadioReason Reason)[] terms =
        [
            (parts.ArtistTerm, RadioReason.SameArtist),
            (parts.NeighborTerm, NeighborReason(taste, track)),
            (parts.RelatedArtistTerm, RadioReason.RelatedArtist),
            (parts.GenreTerm, distance == GenreDistance.Close ? RadioReason.CloseGenre : RadioReason.SameGenre),
        ];
        (double weight, RadioReason reason) = terms.MaxBy(term => term.Weight);
        return weight > 0 ? reason : RadioReason.Similar;
    }

    private static RadioReason NeighborReason(RadioTaste taste, RadioTrackRow track)
    {
        return taste.IsPlaylistNeighbor(track.TrackId) ? RadioReason.SamePlaylist : RadioReason.OftenHeardTogether;
    }

    private static double GenrePartOf(GenreDistance distance)
    {
        return distance switch
        {
            GenreDistance.Same => 1.0,
            GenreDistance.Close => RadioRules.CloseGenreShare,
            _ => 0,
        };
    }

    /// <summary>
    /// The songs the radio played before keep the reason <see cref="RadioReason.PlayedEarlier"/>.
    /// </summary>
    private static IReadOnlyList<RadioPick> Replayed(RadioRequest request, IReadOnlyList<RadioPick> picks)
    {
        HashSet<Guid> played = [.. request.PlayedTrackIds];
        return [.. picks.Select(pick => played.Contains(pick.TrackId)
            ? pick with { Reason = RadioReason.PlayedEarlier }
            : pick)];
    }

    /// <summary>
    /// The songs of unknown genre spread evenly between the others, so they never come in a row.
    /// </summary>
    private static List<RadioPick> Spread(IReadOnlyList<RadioPick> others, IReadOnlyList<RadioPick> spread)
    {
        List<RadioPick> merged = [];
        int next = 0;
        for (int index = 0; index < spread.Count; index++)
        {
            int until = (int)Math.Ceiling((index + 1) * (double)others.Count / (spread.Count + 1));
            while (next < until)
            {
                merged.Add(others[next++]);
            }

            merged.Add(spread[index]);
        }

        while (next < others.Count)
        {
            merged.Add(others[next++]);
        }

        return merged;
    }

    private static IReadOnlyCollection<Guid> LastArtists(
        IReadOnlyList<RadioPick> picked,
        IReadOnlyDictionary<Guid, RadioTrackRow> rows,
        IReadOnlyCollection<Guid> previous)
    {
        return picked.Count > 0 && rows.TryGetValue(picked[^1].TrackId, out RadioTrackRow? last)
            ? last.ArtistIds
            : previous;
    }

    private static string? KeyOf(RadioTrackRow track, IReadOnlyDictionary<Guid, string> genreKeys)
    {
        return track.GenreId is { } id ? genreKeys.GetValueOrDefault(id) : null;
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

    /// <summary>
    /// Whether the radio of an artist, an album or a song takes a song: among its own songs, only once no closer song
    /// is left, or never.
    /// </summary>
    private enum RadioTier
    {
        Main,
        Fallback,
        Never,
    }

    /// <summary>
    /// Everything a draw depends on; <see cref="Scope"/> only for the radio of an artist, an album or a song.
    /// </summary>
    private sealed record RadioDraw(
        RadioRequest Request,
        RadioTaste Taste,
        IReadOnlyDictionary<Guid, double> Feedback,
        IReadOnlyList<RadioPlayRow> Plays,
        DateTimeOffset Now)
    {
        public SeedScope? Scope { get; init; }
    }

    /// <summary>
    /// The genres (with the normalized names of all genres of the library) and the artists of the seed of a radio.
    /// </summary>
    private sealed record SeedScope(
        GenreNeighborhood Neighborhood,
        IReadOnlyDictionary<Guid, string> GenreKeys,
        IReadOnlySet<Guid> Artists)
    {
        public GenreDistance DistanceOf(RadioTrackRow track)
        {
            return Neighborhood.DistanceOf(KeyOf(track, GenreKeys));
        }

        public RadioTier TierOf(RadioTrackRow track)
        {
            if (Neighborhood.IsOpen || track.ArtistIds.Any(Artists.Contains))
            {
                return RadioTier.Main;
            }

            return DistanceOf(track) switch
            {
                GenreDistance.Same or GenreDistance.Close => RadioTier.Main,
                GenreDistance.Unknown => RadioTier.Fallback,
                _ => RadioTier.Never,
            };
        }

        /// <summary>
        /// The genres of the library that are the same as or close to those of the seed.
        /// </summary>
        public IReadOnlyList<Guid> CloseGenreIds()
        {
            return [.. GenreKeys
                .Where(entry => Neighborhood.DistanceOf(entry.Value) is GenreDistance.Same or GenreDistance.Close)
                .Select(entry => entry.Key)];
        }
    }
}
