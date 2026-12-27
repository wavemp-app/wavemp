using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

internal sealed class RadioRepository(WaveMpDbContext dbContext) : IRadioRepository
{
    public Task<bool> ExistsAsync(RadioSeedType type, Guid id, CancellationToken cancellationToken = default)
    {
        return type switch
        {
            RadioSeedType.Genre => dbContext.Genres.AnyAsync(genre => genre.Id == id, cancellationToken),
            RadioSeedType.Mood => dbContext.Moods.AnyAsync(mood => mood.Id == id, cancellationToken),
            RadioSeedType.Artist => dbContext.Artists.AnyAsync(artist => artist.Id == id, cancellationToken),
            RadioSeedType.Album => dbContext.Albums.AnyAsync(album => album.Id == id, cancellationToken),
            RadioSeedType.Track => dbContext.Tracks.AnyAsync(track => track.Id == id, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };
    }

    public Task<string?> FindNameAsync(RadioSeedType type, Guid id, CancellationToken cancellationToken = default)
    {
        return type switch
        {
            RadioSeedType.Genre => dbContext.Genres.AsNoTracking()
                .Where(genre => genre.Id == id)
                .Select(genre => genre.Name)
                .FirstOrDefaultAsync(cancellationToken),
            RadioSeedType.Mood => dbContext.Moods.AsNoTracking()
                .Where(mood => mood.Id == id)
                .Select(mood => mood.Name)
                .FirstOrDefaultAsync(cancellationToken),
            RadioSeedType.Artist => dbContext.Artists.AsNoTracking()
                .Where(artist => artist.Id == id)
                .Select(artist => artist.Name)
                .FirstOrDefaultAsync(cancellationToken),
            RadioSeedType.Album => dbContext.Albums.AsNoTracking()
                .Where(album => album.Id == id)
                .Select(album => album.Title)
                .FirstOrDefaultAsync(cancellationToken),
            RadioSeedType.Track => dbContext.Tracks.AsNoTracking()
                .Where(track => track.Id == id)
                .Select(track => track.Title)
                .FirstOrDefaultAsync(cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };
    }

    public async Task<IReadOnlyDictionary<Guid, string>> ListGenreKeysAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Genres.AsNoTracking()
            .ToDictionaryAsync(genre => genre.Id, genre => genre.NormalizedName, cancellationToken);
    }

    public async Task<IReadOnlyList<RadioPlayRow>> ListPlaysAsync(
        Guid userId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        return await dbContext.PlayHistory.AsNoTracking()
            .Where(entry => entry.UserId == userId)
            .OrderByDescending(entry => entry.PlayedAt)
            .ThenByDescending(entry => entry.Id)
            .Take(limit)
            .Select(entry => new RadioPlayRow(entry.TrackId, entry.PlayedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RadioTrackRow>> ListTracksAsync(
        Guid userId,
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default)
    {
        if (trackIds.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. trackIds.Distinct()];
        return await Project(dbContext.Tracks.AsNoTracking().Where(track => ids.Contains(track.Id)), userId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RadioTrackRow>> ListSeedTracksAsync(
        Guid userId,
        RadioSeedType type,
        Guid id,
        int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        IQueryable<Track> tracks = dbContext.Tracks.AsNoTracking();
        tracks = type switch
        {
            RadioSeedType.Track => tracks.Where(track => track.Id == id),
            RadioSeedType.Album => tracks.Where(track => track.AlbumId == id),
            RadioSeedType.Artist => tracks.Where(track => track.ArtistCredits.Any(credit => credit.ArtistId == id)),
            RadioSeedType.Genre => tracks.Where(track => track.GenreId == id),
            RadioSeedType.Mood => tracks.Where(track => track.MoodId == id),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };

        return await Project(tracks.OrderBy(_ => EF.Functions.Random()).Take(limit), userId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RadioTrackRow>> ListCandidatesAsync(
        RadioCandidateQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(query.Limit);
        Guid userId = query.UserId;
        Guid[] excluded = [.. query.ExcludedTrackIds.Distinct()];

        // A song with the thumbs down of the user is never chosen.
        IQueryable<Track> tracks = RandomSelection.WithoutDislikes(
                dbContext.Tracks.AsNoTracking(),
                dbContext,
                userId)
            .Where(track => track.HasAudio || (query.IncludeVideoOnly && track.HasVideo))
            .Where(track => !excluded.Contains(track.Id));

        if (query.GenreId is { } genreId)
        {
            tracks = tracks.Where(track => track.GenreId == genreId);
        }

        if (query.MoodId is { } moodId)
        {
            tracks = tracks.Where(track => track.MoodId == moodId);
        }

        if (query.ArtistIds is { } artistIds)
        {
            Guid[] artists = [.. artistIds.Distinct()];
            tracks = tracks.Where(track => track.ArtistCredits.Any(credit => artists.Contains(credit.ArtistId)));
        }

        if (query.GenreIds is { } genreIds)
        {
            Guid[] genres = [.. genreIds.Distinct()];
            tracks = tracks.Where(track => track.GenreId != null && genres.Contains(track.GenreId.Value));
        }

        if (query.TrackIds is { } trackIds)
        {
            Guid[] ids = [.. trackIds.Distinct()];
            tracks = tracks.Where(track => ids.Contains(track.Id));
        }

        if (query.PlayedOnly)
        {
            // The songs the user played most, as far as the other filters let them.
            Guid[] played = await dbContext.PlayHistory.AsNoTracking()
                .Where(entry => entry.UserId == userId)
                .Where(entry => tracks.Any(track => track.Id == entry.TrackId))
                .GroupBy(entry => entry.TrackId)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key)
                .Select(group => group.Key)
                .Take(query.Limit)
                .ToArrayAsync(cancellationToken);
            tracks = tracks.Where(track => played.Contains(track.Id));
        }
        else
        {
            tracks = tracks.OrderBy(_ => EF.Functions.Random()).Take(query.Limit);
        }

        return await Project(tracks, userId).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, RadioTrackStats>> ListStatsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default)
    {
        if (trackIds.Count == 0)
        {
            return new Dictionary<Guid, RadioTrackStats>();
        }

        Guid[] ids = [.. trackIds.Distinct()];
        var plays = await dbContext.PlayHistory.AsNoTracking()
            .Where(entry => entry.UserId == userId && ids.Contains(entry.TrackId))
            .GroupBy(entry => entry.TrackId)
            .Select(group => new
            {
                TrackId = group.Key,
                Count = group.Count(),
                LastPlayedAt = group.Max(entry => entry.PlayedAt),
            })
            .ToDictionaryAsync(row => row.TrackId, cancellationToken);
        Dictionary<Guid, int> skips = await dbContext.TrackSkips.AsNoTracking()
            .Where(skip => skip.UserId == userId && ids.Contains(skip.TrackId))
            .GroupBy(skip => skip.TrackId)
            .Select(group => new { TrackId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.TrackId, row => row.Count, cancellationToken);

        Dictionary<Guid, RadioTrackStats> stats = [];
        foreach (Guid id in plays.Keys.Union(skips.Keys))
        {
            plays.TryGetValue(id, out var played);
            skips.TryGetValue(id, out int skipped);
            stats[id] = new RadioTrackStats(played?.Count ?? 0, played?.LastPlayedAt, skipped);
        }

        return stats;
    }

    public async Task<IReadOnlyDictionary<Guid, int>> ListPlaylistNeighborsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> seedTrackIds,
        int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        if (seedTrackIds.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        Guid[] seeds = [.. seedTrackIds.Distinct()];
        IQueryable<Guid> playlistIds = dbContext.PlaylistEntries.AsNoTracking()
            .Where(entry => entry.TrackId != null
                && seeds.Contains(entry.TrackId.Value)
                && entry.Playlist!.UserId == userId)
            .Select(entry => entry.PlaylistId)
            .Distinct();
        return await dbContext.PlaylistEntries.AsNoTracking()
            .Where(entry => entry.TrackId != null
                && playlistIds.Contains(entry.PlaylistId)
                && !seeds.Contains(entry.TrackId.Value))
            .GroupBy(entry => entry.TrackId!.Value)
            .Select(group => new
            {
                TrackId = group.Key,
                Count = group.Select(entry => entry.PlaylistId).Distinct().Count(),
            })
            .OrderByDescending(row => row.Count)
            .ThenBy(row => row.TrackId)
            .Take(limit)
            .ToDictionaryAsync(row => row.TrackId, row => row.Count, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> ListFavoriteArtistIdsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Favorite> favorites = dbContext.Favorites
            .AsNoTracking()
            .Where(favorite => favorite.UserId == userId);
        List<Guid> artists = await favorites
            .Where(favorite => favorite.Type == FavoriteType.Artist && favorite.ArtistId != null)
            .Select(favorite => favorite.ArtistId!.Value)
            .ToListAsync(cancellationToken);
        List<Guid> albumArtists = await dbContext.Set<AlbumArtistCredit>().AsNoTracking()
            .Where(credit => favorites.Any(favorite =>
                favorite.Type == FavoriteType.Album && favorite.AlbumId == credit.AlbumId))
            .Select(credit => credit.ArtistId)
            .ToListAsync(cancellationToken);
        return [.. artists.Concat(albumArtists).Distinct()];
    }

    public async Task<RadioStationsRow> ListStationsAsync(
        Guid userId,
        int plays,
        int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(plays);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        IQueryable<Track> recent = dbContext.PlayHistory.AsNoTracking()
            .Where(entry => entry.UserId == userId)
            .OrderByDescending(entry => entry.PlayedAt)
            .Take(plays)
            .Select(entry => entry.Track!);
        IQueryable<Track> library = dbContext.Tracks.AsNoTracking();

        List<Guid> genreIds = await TopAsync(
            recent.Where(track => track.GenreId != null).Select(track => track.GenreId!.Value),
            library.Where(track => track.GenreId != null).Select(track => track.GenreId!.Value),
            limit,
            cancellationToken);
        List<Guid> moodIds = await TopAsync(
            recent.Where(track => track.MoodId != null).Select(track => track.MoodId!.Value),
            library.Where(track => track.MoodId != null).Select(track => track.MoodId!.Value),
            limit,
            cancellationToken);
        List<Guid> artistIds = await TopAsync(
            recent.SelectMany(track => track.ArtistCredits.Select(credit => credit.ArtistId)),
            dbContext.Set<TrackArtistCredit>().AsNoTracking().Select(credit => credit.ArtistId),
            limit,
            cancellationToken);

        Dictionary<Guid, RadioStationRow> genres = await dbContext.Genres.AsNoTracking()
            .Where(genre => genreIds.Contains(genre.Id))
            .Select(genre => new RadioStationRow(
                genre.Id,
                genre.Name,
                dbContext.Tracks.Count(track => track.GenreId == genre.Id)))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        Dictionary<Guid, RadioStationRow> moods = await dbContext.Moods.AsNoTracking()
            .Where(mood => moodIds.Contains(mood.Id))
            .Select(mood => new RadioStationRow(
                mood.Id,
                mood.Name,
                dbContext.Tracks.Count(track => track.MoodId == mood.Id)))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        Dictionary<Guid, RadioStationRow> artists = await dbContext.Artists.AsNoTracking()
            .Where(artist => artistIds.Contains(artist.Id))
            .Select(artist => new RadioStationRow(
                artist.Id,
                artist.Name,
                dbContext.Tracks.Count(track => track.ArtistCredits.Any(credit => credit.ArtistId == artist.Id))))
            .ToDictionaryAsync(row => row.Id, cancellationToken);

        return new RadioStationsRow(
            [.. genreIds.Where(genres.ContainsKey).Select(id => genres[id])],
            [.. moodIds.Where(moods.ContainsKey).Select(id => moods[id])],
            [.. artistIds.Where(artists.ContainsKey).Select(id => artists[id])]);
    }

    /// <summary>
    /// The ids the user heard most (ties by id), then those the library has most often, at most
    /// <paramref name="limit"/>.
    /// </summary>
    private static async Task<List<Guid>> TopAsync(
        IQueryable<Guid> heard,
        IQueryable<Guid> library,
        int limit,
        CancellationToken cancellationToken)
    {
        List<Guid> top = await heard
            .GroupBy(id => id)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key)
            .Select(group => group.Key)
            .Take(limit)
            .ToListAsync(cancellationToken);
        if (top.Count < limit)
        {
            List<Guid> largest = await library
                .GroupBy(id => id)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key)
                .Select(group => group.Key)
                .Take(limit * 2)
                .ToListAsync(cancellationToken);
            top.AddRange(largest.Where(id => !top.Contains(id)).Take(limit - top.Count));
        }

        return top;
    }

    private IQueryable<RadioTrackRow> Project(IQueryable<Track> tracks, Guid userId)
    {
        return tracks.Select(track => new RadioTrackRow(
            track.Id,
            track.ArtistCredits.OrderBy(credit => credit.Position).Select(credit => credit.ArtistId).ToList(),
            track.AlbumId,
            track.GenreId,
            track.MoodId,
            track.Year,
            track.HasAudio,
            dbContext.Favorites.Any(favorite => favorite.UserId == userId && favorite.TrackId == track.Id),
            dbContext.TrackRatings
                .Where(rating => rating.UserId == userId && rating.TrackId == track.Id)
                .Select(rating => rating.Rating)
                .FirstOrDefault(),
            dbContext.TrackDislikes.Any(dislike => dislike.UserId == userId && dislike.TrackId == track.Id)));
    }
}
