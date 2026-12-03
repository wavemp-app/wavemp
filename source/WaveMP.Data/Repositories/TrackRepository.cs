using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Data.Texts;

namespace WaveMP.Data.Repositories;

internal sealed class TrackRepository(WaveMpDbContext dbContext, RandomSeeds? seeds = null) : ITrackRepository
{
    /// <summary>
    /// Weights of a match of the artist and of the album against a match of the title in the relevance.
    /// </summary>
    private const double ArtistWeight = 0.9;
    private const double AlbumWeight = 0.8;

    private const string BinaryCollation = "C";

    /// <summary>
    /// The seeds of the weighted random selections; tests pass their own to repeat the draws.
    /// </summary>
    private readonly RandomSeeds _seeds = seeds ?? RandomSeeds.Shared;

    public Task<Page<TrackRow>> ListAsync(TrackListQuery query, CancellationToken cancellationToken = default)
    {
        IQueryable<Track> tracks = Filter(dbContext.Tracks.AsNoTracking(), query);
        return Project(Sort(tracks, query).ThenBy(track => track.Id), query.UserId)
            .ToPageAsync(query.Offset, query.Limit, cancellationToken);
    }

    public async Task<IReadOnlyList<GroupKeyRow>> ListGroupKeysAsync(
        TrackListQuery query,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Track> tracks = Filter(dbContext.Tracks.AsNoTracking(), query);
        return await Sort(tracks, query)
            .ThenBy(track => track.Id)
            .Select(GroupKeyOf(query.Sort))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GroupKeyRow>> ListGroupKeysAsync(
        TrackSortField sort,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        Guid[] distinct = [.. ids.Distinct()];
        return await dbContext.Tracks.AsNoTracking()
            .Where(track => distinct.Contains(track.Id))
            .Select(GroupKeyOf(sort))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GroupGenreRow>> ListGroupGenresAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        Guid[] distinct = [.. ids.Distinct()];
        return await dbContext.Genres.AsNoTracking()
            .Where(genre => distinct.Contains(genre.Id))
            .Select(genre => new GroupGenreRow(genre.Id, genre.Name))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The group key of a track in a list sorted by the key: the sort group of the text the list is sorted by (see
    /// <see cref="LetterOf"/>), none for the keys that do not sort by a text.
    /// </summary>
    private static Expression<Func<Track, GroupKeyRow>> GroupKeyOf(TrackSortField sort)
    {
        Expression<Func<Track, string?, GroupKeyRow>> row = (track, letter) => new GroupKeyRow(
            track.Id,
            track.AlbumId,
            track.ArtistId,
            track.GenreId,
            track.Year,
            letter);
        Expression<Func<Track, string?>> none = _ => null;
        return row.Bind(LetterOf(sort) ?? none);
    }

    /// <summary>
    /// The sort group (see <see cref="SortGroups"/>) of the text a sort key sorts the tracks by: the album artist (for
    /// tracks without album the artist of the track), the album title, the artist, the genre or the title;
    /// <see cref="SortGroups.Other"/> for tracks without that text; <c>null</c> for the keys that do not sort by a
    /// text. The list sorts by it before the text, so every group stays together.
    /// </summary>
    private static Expression<Func<Track, string?>>? LetterOf(TrackSortField sort)
    {
        return sort switch
        {
            TrackSortField.AlbumArtist => track =>
                (track.Album != null ? track.Album.AlbumArtist!.SortGroup : track.Artist!.SortGroup)
                ?? SortGroups.Other,
            TrackSortField.Album => track => track.Album!.SortGroup ?? SortGroups.Other,
            TrackSortField.Artist => track => track.Artist!.SortGroup ?? SortGroups.Other,
            TrackSortField.Genre => track => track.Genre!.SortGroup ?? SortGroups.Other,
            TrackSortField.Title => track => track.SortGroup,
            _ => null,
        };
    }

    public async Task<Page<TrackRow>> ListRandomAsync(
        RandomTrackQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(query.Limit);
        IQueryable<Track> tracks = dbContext.Tracks.AsNoTracking().Where(track => track.HasAudio);
        tracks = OfSource(tracks, query.SourceId);
        tracks = MyMusicOf(tracks, query.UserId, query.MyMusic);

        int total = await RandomSelection.WithoutDislikes(tracks, dbContext, query.UserId)
            .CountAsync(cancellationToken);
        List<Guid> ids = await RandomSelection.Weighted(tracks, dbContext, query.UserId, _seeds.Next())
            .Take(query.Limit)
            .Select(track => track.Id)
            .ToListAsync(cancellationToken);

        // The rows in the order of the draw.
        var rows = (await ListByIdsAsync(ids, query.UserId, cancellationToken)).ToDictionary(row => row.Id);
        List<TrackRow> items = [.. ids.Where(rows.ContainsKey).Select(id => rows[id])];
        return new Page<TrackRow>(items, 0, query.Limit, total);
    }

    public Task<TrackRow?> FindAsync(Guid id, Guid? userId = null, CancellationToken cancellationToken = default)
    {
        return Project(dbContext.Tracks.AsNoTracking().Where(track => track.Id == id), userId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Tracks.AnyAsync(track => track.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<TrackRow>> ListByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        Guid[] distinct = [.. ids.Distinct()];
        return await Project(dbContext.Tracks.AsNoTracking().Where(track => distinct.Contains(track.Id)), userId)
            .ToListAsync(cancellationToken);
    }

    public async Task<TrackFileRow?> FindPrimaryFileAsync(
        Guid trackId,
        MediaFileKind kind,
        CancellationToken cancellationToken = default)
    {
        // Checks that the track exists and reads the corrections of its song segments in one query.
        var manual = await dbContext.Tracks.AsNoTracking()
            .Where(track => track.Id == trackId)
            .Select(track => new
            {
                AudioStart = track.AudioSongStartMilliseconds,
                AudioEnd = track.AudioSongEndMilliseconds,
                VideoStart = track.VideoSongStartMilliseconds,
                VideoEnd = track.VideoSongEndMilliseconds,
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (manual is null)
        {
            return null;
        }

        MediaFile? file = await dbContext.MediaFiles.AsNoTracking()
            .Include(file => file.Analysis)
            .Where(file => file.TrackId == trackId && file.Kind == kind && file.IsPrimary)
            .OrderBy(file => file.Id)
            .FirstOrDefaultAsync(cancellationToken);
        return kind == MediaFileKind.Video
            ? new TrackFileRow(trackId, file, manual.VideoStart, manual.VideoEnd)
            : new TrackFileRow(trackId, file, manual.AudioStart, manual.AudioEnd);
    }

    public async Task<bool> SetManualSongSegmentAsync(
        Guid trackId,
        MediaFileKind kind,
        int? startMilliseconds,
        int? endMilliseconds,
        CancellationToken cancellationToken = default)
    {
        // Not a change of the content of the library, so the time of the last change stays.
        IQueryable<Track> tracks = dbContext.Tracks.Where(track => track.Id == trackId);
        int changed = kind == MediaFileKind.Video
            ? await tracks.ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(track => track.VideoSongStartMilliseconds, startMilliseconds)
                    .SetProperty(track => track.VideoSongEndMilliseconds, endMilliseconds),
                cancellationToken)
            : await tracks.ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(track => track.AudioSongStartMilliseconds, startMilliseconds)
                    .SetProperty(track => track.AudioSongEndMilliseconds, endMilliseconds),
                cancellationToken);
        return changed > 0;
    }

    public Task<Page<MediaFile>> ListFilesAsync(
        TrackFileListQuery query,
        CancellationToken cancellationToken = default)
    {
        IQueryable<MediaFile> files = dbContext.MediaFiles.AsNoTracking().Where(file => file.TrackId == query.TrackId);
        if (query.Kind is { } kind)
        {
            files = files.Where(file => file.Kind == kind);
        }

        // The kind is stored as its name; its order comes from an expression, not from the text.
        IOrderedQueryable<MediaFile> sorted = query.Sort switch
        {
            MediaFileSortField.Name => files.OrderBy(file => file.FileName, query.Direction),
            MediaFileSortField.Size => files
                .OrderBy(file => file.Size, query.Direction)
                .ThenBy(file => file.FileName),
            _ => files
                .OrderBy(
                    file => file.Kind == MediaFileKind.Audio ? 0 : file.Kind == MediaFileKind.Video ? 1 : 2,
                    query.Direction)
                .ThenByDescending(file => file.IsPrimary)
                .ThenBy(file => file.FileName),
        };

        return sorted.ThenBy(file => file.Id).ToPageAsync(query.Offset, query.Limit, cancellationToken);
    }

    public Task<Page<GenreRow>> ListGenresAsync(GenreListQuery query, CancellationToken cancellationToken = default)
    {
        return SortedGenres(query)
            .Select(genre => new GenreRow(genre.Id, genre.Name, genre.TrackCount, genre.AlbumCount))
            .ToPageAsync(query.Offset, query.Limit, cancellationToken);
    }

    public async Task<IReadOnlyList<GroupKeyRow>> ListGenreGroupKeysAsync(
        GenreListQuery query,
        CancellationToken cancellationToken = default)
    {
        bool byName = query.Sort == GenreSortField.Name;
        return await SortedGenres(query)
            .Select(genre => new GroupKeyRow(genre.Id, null, null, genre.Id, null, byName ? genre.Group : null))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GroupKeyRow>> ListGenreGroupKeysAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        Guid[] distinct = [.. ids.Distinct()];
        return await dbContext.Genres.AsNoTracking()
            .Where(genre => distinct.Contains(genre.Id))
            .Select(genre => new GroupKeyRow(genre.Id, null, null, genre.Id, null, genre.SortGroup))
            .ToListAsync(cancellationToken);
    }

    public Task<Page<MoodRow>> ListMoodsAsync(MoodListQuery query, CancellationToken cancellationToken = default)
    {
        return SortedMoods(query)
            .Select(mood => new MoodRow(mood.Id, mood.Name, mood.TrackCount, mood.AlbumCount))
            .ToPageAsync(query.Offset, query.Limit, cancellationToken);
    }

    public async Task<IReadOnlyList<GroupKeyRow>> ListMoodGroupKeysAsync(
        MoodListQuery query,
        CancellationToken cancellationToken = default)
    {
        bool byName = query.Sort == MoodSortField.Name;
        return await SortedMoods(query)
            .Select(mood => new GroupKeyRow(mood.Id, null, null, null, null, byName ? mood.Group : null))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GroupKeyRow>> ListMoodGroupKeysAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        Guid[] distinct = [.. ids.Distinct()];
        return await dbContext.Moods.AsNoTracking()
            .Where(mood => distinct.Contains(mood.Id))
            .Select(mood => new GroupKeyRow(mood.Id, null, null, null, null, mood.SortGroup))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The genres of the tracks with their counts, filtered and sorted as requested: by name, that is by sort group
    /// (see <see cref="SortGroups"/>) and normalized name, so each letter stays together, or by the number of tracks.
    /// Ties are sorted by the normalized name, which is unique.
    /// </summary>
    private IOrderedQueryable<CountedEntry> SortedGenres(GenreListQuery query)
    {
        IQueryable<Track> tracks = OfSource(
                MyMusicOf(dbContext.Tracks.AsNoTracking(), query.UserId, query.MyMusic),
                query.SourceId)
            .Where(track => track.Genre != null);
        if (query.Search is { } search)
        {
            string pattern = LikePatterns.Contains(search);
            tracks = tracks.Where(track =>
                EF.Functions.ILike(track.Genre!.Name, pattern, LikePatterns.EscapeCharacter)
                || EF.Functions.TrigramsAreWordSimilar(search, track.Genre!.Name));
        }

        IQueryable<CountedEntry> genres = tracks
            .GroupBy(track => new
            {
                Id = track.GenreId!.Value,
                track.Genre!.Name,
                track.Genre.NormalizedName,
                track.Genre.SortGroup,
            })
            .Select(group => new CountedEntry
            {
                Id = group.Key.Id,
                Name = group.Key.Name,
                Key = group.Key.NormalizedName,
                Group = group.Key.SortGroup,
                TrackCount = group.Count(),
                AlbumCount = group
                    .Where(track => track.AlbumId != null)
                    .Select(track => track.AlbumId)
                    .Distinct()
                    .Count(),
            });

        return query.Sort == GenreSortField.TrackCount
            ? genres.OrderBy(genre => genre.TrackCount, query.Direction).ThenBy(genre => genre.Key)
            : genres.OrderByGroup(genre => genre.Group, query.Direction).ThenBy(genre => genre.Key, query.Direction);
    }

    /// <summary>
    /// The moods of the tracks with their counts, filtered and sorted like <see cref="SortedGenres"/>.
    /// </summary>
    private IOrderedQueryable<CountedEntry> SortedMoods(MoodListQuery query)
    {
        IQueryable<CountedEntry> moods = OfSource(
                MyMusicOf(dbContext.Tracks.AsNoTracking(), query.UserId, query.MyMusic),
                query.SourceId)
            .Where(track => track.Mood != null)
            .GroupBy(track => new
            {
                Id = track.MoodId!.Value,
                track.Mood!.Name,
                track.Mood.NormalizedName,
                track.Mood.SortGroup,
            })
            .Select(group => new CountedEntry
            {
                Id = group.Key.Id,
                Name = group.Key.Name,
                Key = group.Key.NormalizedName,
                Group = group.Key.SortGroup,
                TrackCount = group.Count(),
                AlbumCount = group
                    .Where(track => track.AlbumId != null)
                    .Select(track => track.AlbumId)
                    .Distinct()
                    .Count(),
            });

        return query.Sort == MoodSortField.TrackCount
            ? moods.OrderBy(mood => mood.TrackCount, query.Direction).ThenBy(mood => mood.Key)
            : moods.OrderByGroup(mood => mood.Group, query.Direction).ThenBy(mood => mood.Key, query.Direction);
    }

    /// <summary>
    /// A genre or mood with the numbers of its tracks and albums, its normalized name as key and its sort group. Set by
    /// an initializer, so the database can sort by its members.
    /// </summary>
    private sealed class CountedEntry
    {
        public required Guid Id { get; init; }

        public required string Name { get; init; }

        public required string Key { get; init; }

        public required string Group { get; init; }

        public required int TrackCount { get; init; }

        public required int AlbumCount { get; init; }
    }

    public Task<Page<YearRow>> ListYearsAsync(YearListQuery query, CancellationToken cancellationToken = default)
    {
        return OfSource(MyMusicOf(dbContext.Tracks.AsNoTracking(), query.UserId, query.MyMusic), query.SourceId)
            .Where(track => track.Year != null)
            .GroupBy(track => track.Year!.Value)
            .Select(group => new
            {
                Year = group.Key,
                TrackCount = group.Count(),
                AlbumCount = group
                    .Where(track => track.AlbumId != null)
                    .Select(track => track.AlbumId)
                    .Distinct()
                    .Count(),
            })
            .OrderBy(year => year.Year, query.Direction)
            .Select(year => new YearRow(year.Year, year.TrackCount, year.AlbumCount))
            .ToPageAsync(query.Offset, query.Limit, cancellationToken);
    }

    private IQueryable<Track> Filter(IQueryable<Track> tracks, TrackListQuery query)
    {
        if (query.Search is { } search)
        {
            // By the title, by one of the artists (like the artist list finds them) or by the album title.
            var librarySearch = LibrarySearch.Of(search);
            IQueryable<Guid> artistIds = dbContext.Artists
                .Where(librarySearch.ArtistMatches())
                .Select(artist => artist.Id);
            IQueryable<Guid> albumIds = dbContext.Albums
                .Where(librarySearch.Matches<Album>(album => album.Title, album => album.SearchKey))
                .Select(album => album.Id);
            Expression<Func<Track, bool>> byTitle = librarySearch.Matches<Track>(
                track => track.Title,
                track => track.SearchKey);
            tracks = tracks.Where(byTitle.OrElse(track =>
                track.ArtistCredits.Any(credit => artistIds.Contains(credit.ArtistId))
                || (track.AlbumId != null && albumIds.Contains(track.AlbumId.Value))));
        }

        if (query.ArtistId is { } artistId)
        {
            // As one of the artists of the track or of its album.
            tracks = tracks.Where(track =>
                track.ArtistCredits.Any(credit => credit.ArtistId == artistId)
                || (track.Album != null && track.Album.ArtistCredits.Any(credit => credit.ArtistId == artistId)));
        }

        if (query.AlbumId is { } albumId)
        {
            tracks = tracks.Where(track => track.AlbumId == albumId);
        }

        if (query.Genre is { } genre)
        {
            string? genreKey = NameKeys.Of(genre);
            tracks = tracks.Where(track => track.Genre != null && track.Genre.NormalizedName == genreKey);
        }

        if (query.Mood is { } mood)
        {
            string? moodKey = NameKeys.Of(mood);
            tracks = tracks.Where(track => track.Mood != null && track.Mood.NormalizedName == moodKey);
        }

        if (query.Year is { } year)
        {
            tracks = tracks.Where(track => track.Year == year);
        }

        if (query.HasAudio is { } hasAudio)
        {
            tracks = tracks.Where(track => track.HasAudio == hasAudio);
        }

        if (query.HasVideo is { } hasVideo)
        {
            tracks = tracks.Where(track => track.HasVideo == hasVideo);
        }

        tracks = OfSource(tracks, query.SourceId);
        tracks = MyMusicOf(tracks, query.UserId, query.MyMusic);
        if (query.MinRating is { } minRating)
        {
            Guid userId = MyMusicQueries.RequireUser(query.UserId, "The rating filter");
            tracks = tracks.Where(track => dbContext.TrackRatings.Any(rating =>
                rating.UserId == userId && rating.TrackId == track.Id && rating.Rating >= minRating));
        }

        return tracks;
    }

    private static IQueryable<Track> OfSource(IQueryable<Track> tracks, Guid? sourceId)
    {
        return sourceId is { } id ? tracks.Where(track => track.SourceId == id) : tracks;
    }

    private IQueryable<Track> MyMusicOf(IQueryable<Track> tracks, Guid? userId, bool myMusic)
    {
        return myMusic
            ? MyMusicQueries.Filter(tracks, dbContext, MyMusicQueries.RequireUser(userId, "My music"))
            : tracks;
    }

    /// <summary>
    /// The relevance of a track: the score of its title or, a little lower, of its first artist or of its album title.
    /// </summary>
    private static Expression<Func<Track, double>> Relevance(LibrarySearch search)
    {
        Expression<Func<Track, double>> artist = LibrarySearch.Apply<Track, Artist, double>(
            search.ArtistScore(),
            track => track.Artist!);
        Expression<Func<Track, double>> album = LibrarySearch.Apply<Track, Album, double>(
            search.Score<Album>(album => album.Title, album => album.SearchKey),
            track => track.Album!);
        return LibrarySearch.Best(
            search.Score<Track>(track => track.Title, track => track.SearchKey),
            (artist, ArtistWeight),
            (album, AlbumWeight));
    }

    /// <summary>
    /// Sorts by the key in the direction; keys that group by album keep the tracks of an album together in the order
    /// of disc and track number, which always ascends. The keys that sort by a text sort by its sort group first (see
    /// <see cref="LetterOf"/>) and then by its normalized key and by the id of the entry it names, so each group of
    /// the list (letter, album, artist, genre) stays together in both directions; tracks without year come last.
    /// </summary>
    private IOrderedQueryable<Track> Sort(IQueryable<Track> tracks, TrackListQuery query)
    {
        SortDirection direction = query.Direction;
        string? search = query.Search;
        if (query.Sort == TrackSortField.Rating)
        {
            Guid userId = MyMusicQueries.RequireUser(query.UserId, "Sorting by rating");
            IQueryable<TrackRating> ratings = dbContext.TrackRatings.Where(rating => rating.UserId == userId);

            // Unrated tracks count as 0; ties by the time of the rating, the latest first.
            return ThenByAlbum(tracks
                .OrderBy(
                    track => ratings
                        .Where(rating => rating.TrackId == track.Id)
                        .Select(rating => rating.Rating)
                        .FirstOrDefault(),
                    direction)
                .ThenByDescending(track => ratings
                    .Where(rating => rating.TrackId == track.Id)
                    .Select(rating => (DateTimeOffset?)rating.UpdatedAt)
                    .FirstOrDefault()));
        }

        return query.Sort switch
        {
            // Tracks without album come last, by their artist.
            TrackSortField.Album => ThenByAlbum(tracks
                .OrderByGroup(LetterOf(TrackSortField.Album)!, direction)
                .ThenBy(track => track.Album!.NormalizedTitle, direction)
                .ThenBy(track => track.AlbumId)
                .ThenBy(track => track.Album == null ? track.Artist!.NormalizedName : null)
                .ThenBy(track => track.Album == null ? track.ArtistId : null)),
            TrackSortField.Title => tracks
                .OrderByGroup(LetterOf(TrackSortField.Title)!, direction)
                .ThenBy(track => track.NormalizedTitle, direction)
                .ThenBy(track => track.Title, direction),
            TrackSortField.Artist => ThenByAlbum(tracks
                .OrderByGroup(LetterOf(TrackSortField.Artist)!, direction)
                .ThenBy(track => track.Artist!.NormalizedName, direction)
                .ThenBy(track => track.ArtistId)
                .ThenBy(track => track.Album!.NormalizedTitle)),
            TrackSortField.Duration => tracks.OrderBy(track => track.Duration, direction),
            TrackSortField.Year => ThenByAlbum(tracks
                .OrderBy(track => track.Year == null)
                .ThenBy(track => track.Year, direction)
                .ThenBy(track => track.Album!.NormalizedTitle)),
            TrackSortField.Genre => ThenByAlbum(tracks
                .OrderByGroup(LetterOf(TrackSortField.Genre)!, direction)
                .ThenBy(track => track.Genre!.NormalizedName, direction)
                .ThenBy(track => track.GenreId)
                .ThenBy(track => track.Album!.NormalizedTitle)),
            // Tracks of one folder are found at the same time, so albums stay together.
            TrackSortField.FirstSeenAt => ThenByAlbum(tracks.OrderBy(track => track.FirstSeenAt, direction)),
            TrackSortField.Relevance when search is not null => tracks
                .OrderBy(Relevance(LibrarySearch.Of(search)), direction)
                .ThenBy(track => track.Title),
            // Album artist; tracks without album by their own artist. Unknown artists come last.
            _ => ThenByAlbum(tracks
                .OrderByGroup(LetterOf(TrackSortField.AlbumArtist)!, direction)
                .ThenBy(
                    track => track.Album != null
                        ? track.Album.AlbumArtist!.NormalizedName
                        : track.Artist!.NormalizedName,
                    direction)
                .ThenBy(track => track.Album!.NormalizedTitle)),
        };
    }

    private static IOrderedQueryable<Track> ThenByAlbum(IOrderedQueryable<Track> sorted)
    {
        return sorted
            .ThenBy(track => track.AlbumId)
            .ThenBy(track => track.DiscNumber)
            .ThenBy(track => track.TrackNumber)
            .ThenBy(track => track.Title);
    }

    /// <summary>
    /// A track has a cover if it has its own, its album has one or another track of its album has one, the same
    /// covers the cover of a track falls back to. Favorite, rating and thumbs down are those of the user; without a
    /// user, no track is a favorite, rated or disliked.
    /// </summary>
    private IQueryable<TrackRow> Project(IQueryable<Track> tracks, Guid? userId)
    {
        // No user has the empty id, so the subqueries find nothing without a user.
        Guid user = userId ?? Guid.Empty;
        return tracks.Select(track => new TrackRow(
            track.Id,
            track.Title,
            track.ArtistId,
            track.Artist != null ? track.Artist.Name : null,
            track.AlbumId,
            track.Album != null ? track.Album.Title : null,
            track.Album != null ? track.Album.AlbumArtistId : null,
            track.Album != null && track.Album.AlbumArtist != null ? track.Album.AlbumArtist.Name : null,
            track.Album != null && track.Album.IsCompilation,
            track.TrackNumber,
            track.DiscNumber,
            track.Year,
            track.Genre != null ? track.Genre.Name : null,
            track.Duration,
            track.HasAudio,
            track.HasVideo,
            track.Covers.Any()
                || (track.AlbumId != null
                    && dbContext.Covers.Any(cover =>
                        cover.AlbumId == track.AlbumId
                        || (cover.Source == CoverSource.Embedded
                            && cover.Track != null
                            && cover.Track.AlbumId == track.AlbumId)))
                || dbContext.OnlineCovers.Any(cover =>
                    cover.TrackId == track.Id
                    || (track.AlbumId != null
                        && cover.AlbumId == track.AlbumId)),
            track.FirstSeenAt,
            dbContext.Favorites.Any(favorite => favorite.UserId == user && favorite.TrackId == track.Id),
            dbContext.TrackRatings
                .Where(rating => rating.UserId == user && rating.TrackId == track.Id)
                .Select(rating => rating.Rating)
                .FirstOrDefault(),
            track.ArtistCredits
                .OrderBy(credit => credit.Position)
                .Select(credit => new ArtistCreditRow(credit.ArtistId, credit.Artist!.Name, credit.Role))
                .ToList(),
            track.Album != null
                ? track.Album.ArtistCredits
                    .OrderBy(credit => credit.Position)
                    .Select(credit => new ArtistCreditRow(credit.ArtistId, credit.Artist!.Name, ArtistRole.Main))
                    .ToList()
                : null,
            dbContext.TrackDislikes.Any(dislike => dislike.UserId == user && dislike.TrackId == track.Id),
            track.Mood != null ? track.Mood.Name : null));
    }
}
