using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WaveMP.Data.Entities;
using WaveMP.Data.Extensions;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

internal sealed class WantedTrackRepository(WaveMpDbContext dbContext) : IWantedTrackRepository
{
    private static readonly Expression<Func<WantedTrack, WantedTrackRow>> _row = track => new WantedTrackRow(
        track.Id,
        track.Title,
        track.Artist,
        track.Album,
        track.Duration,
        track.CreatedAt,
        track.DeclinedAt);

    public async Task<IReadOnlyList<WantedTrackRow>> ListOpenAsync(CancellationToken cancellationToken = default)
    {
        return await Wanted()
            .OrderBy(track => track.Id)
            .Select(_row)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WantedTrackRow>> ListByTitleKeysAsync(
        IReadOnlyCollection<string> titleKeys,
        CancellationToken cancellationToken = default)
    {
        if (titleKeys.Count == 0)
        {
            return [];
        }

        string[] keys = [.. titleKeys.Distinct(StringComparer.Ordinal)];
        return await dbContext.WantedTracks.AsNoTracking()
            .Where(track => keys.Contains(track.TitleKey))
            .OrderBy(track => track.Id)
            .Select(_row)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WantedTrackRow>> ListByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        Guid[] distinct = [.. ids.Distinct()];
        return await dbContext.WantedTracks.AsNoTracking()
            .Where(track => distinct.Contains(track.Id))
            .Select(_row)
            .ToListAsync(cancellationToken);
    }

    public Task<IReadOnlyList<LibrarySongRow>> ListLibrarySongsAsync(
        IReadOnlyCollection<string> titleKeys,
        IReadOnlyCollection<string> artistKeys,
        CancellationToken cancellationToken = default)
    {
        string[] titles = [.. titleKeys.Distinct(StringComparer.Ordinal)];
        string[] artists = [.. artistKeys.Distinct(StringComparer.Ordinal)];
        if (titles.Length == 0 && artists.Length == 0)
        {
            return Task.FromResult<IReadOnlyList<LibrarySongRow>>([]);
        }

        return SongsAsync(
            dbContext.Tracks.AsNoTracking().Where(track => titles.Contains(track.NormalizedTitle)
                || track.ArtistCredits.Any(credit => artists.Contains(credit.Artist!.NormalizedName))),
            cancellationToken);
    }

    public async Task<IReadOnlyList<LibraryFileRow>> ListTrackFilesByNamesAsync(
        IReadOnlyCollection<string> fileNames,
        CancellationToken cancellationToken = default)
    {
        string[] names = [.. fileNames.Select(name => name.ToLowerInvariant()).Distinct(StringComparer.Ordinal)];
        if (names.Length == 0)
        {
            return [];
        }

        return await dbContext.MediaFiles.AsNoTracking()
            .Where(file => file.TrackId != null
                && (file.Kind == MediaFileKind.Audio || file.Kind == MediaFileKind.Video)
                && names.Contains(file.FileName.ToLower()))
            .OrderBy(file => file.Id)
            .Select(file => new LibraryFileRow(file.TrackId!.Value, file.RelativePath))
            .ToListAsync(cancellationToken);
    }

    public Task<IReadOnlyList<LibrarySongRow>> ListLibrarySongsByIdsAsync(
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default)
    {
        if (trackIds.Count == 0)
        {
            return Task.FromResult<IReadOnlyList<LibrarySongRow>>([]);
        }

        Guid[] ids = [.. trackIds.Distinct()];
        return SongsAsync(dbContext.Tracks.AsNoTracking().Where(track => ids.Contains(track.Id)), cancellationToken);
    }

    public async Task<Page<WantedTrackListItem>> ListAsync(
        WantedTrackListQuery query,
        CancellationToken cancellationToken = default)
    {
        IQueryable<WantedTrack> tracks = Wanted();
        tracks = query.State switch
        {
            WantedTrackState.Declined => tracks.Where(track => track.DeclinedAt != null),
            WantedTrackState.PossibleMatches => tracks.Where(track =>
                track.Matches.Any(match => match.DismissedAt == null)),
            _ => tracks.Where(track => track.DeclinedAt == null),
        };

        if (query.MatchTrackId is { } matchTrackId)
        {
            tracks = tracks.Where(track =>
                track.Matches.Any(match => match.TrackId == matchTrackId && match.DismissedAt == null));
        }

        if (query.Search is { } search)
        {
            string pattern = LikePatterns.Contains(search);
            tracks = tracks.Where(track =>
                EF.Functions.ILike(track.Title, pattern, LikePatterns.EscapeCharacter)
                || (track.Artist != null && EF.Functions.ILike(track.Artist, pattern, LikePatterns.EscapeCharacter))
                || (track.Album != null && EF.Functions.ILike(track.Album, pattern, LikePatterns.EscapeCharacter)));
        }

        IOrderedQueryable<WantedTrack> sorted = query.Sort switch
        {
            WantedTrackSortField.Title => tracks.OrderBy(track => track.TitleKey, query.Direction),
            WantedTrackSortField.Artist => tracks.OrderBy(track => track.ArtistKey, query.Direction),
            WantedTrackSortField.Wishes => tracks.OrderBy(
                track => dbContext.PlaylistEntries.Count(entry => entry.WantedTrackId == track.Id),
                query.Direction),
            _ => tracks.OrderBy(track => track.CreatedAt, query.Direction),
        };

        Page<WantedTrackRow> page = await sorted
            .ThenBy(track => track.Id)
            .Select(_row)
            .ToPageAsync(query.Offset, query.Limit, cancellationToken);
        IReadOnlyList<WantedTrackListItem> items = await WithDetailsAsync(page.Items, cancellationToken);
        return new Page<WantedTrackListItem>(items, page.Offset, page.Limit, page.Total);
    }

    public async Task<WantedTrackListItem?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        WantedTrackRow? row = await dbContext.WantedTracks.AsNoTracking()
            .Where(track => track.Id == id)
            .Select(_row)
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : (await WithDetailsAsync([row], cancellationToken))[0];
    }

    public async Task<bool> SetDeclinedAsync(
        Guid id,
        DateTimeOffset? declinedAt,
        Guid? userId,
        CancellationToken cancellationToken = default)
    {
        if (declinedAt is null)
        {
            return await dbContext.WantedTracks
                .Where(track => track.Id == id)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(track => track.DeclinedAt, (DateTimeOffset?)null)
                        .SetProperty(track => track.DeclinedByUserId, (Guid?)null),
                    cancellationToken) > 0;
        }

        // Marking it again keeps who marked it first and when.
        int changed = await dbContext.WantedTracks
            .Where(track => track.Id == id && track.DeclinedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(track => track.DeclinedAt, declinedAt)
                    .SetProperty(track => track.DeclinedByUserId, userId),
                cancellationToken);
        return changed > 0 || await dbContext.WantedTracks.AnyAsync(track => track.Id == id, cancellationToken);
    }

    public Task<WantedTrackAttachStatus> AttachAsync(
        Guid wantedTrackId,
        Guid trackId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        IExecutionStrategy strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(
            async token =>
            {
                await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(token);
                await dbContext.LockWantedTracksAsync(token);
                if (!await dbContext.WantedTracks.AnyAsync(track => track.Id == wantedTrackId, token))
                {
                    return WantedTrackAttachStatus.WantedTrackNotFound;
                }

                if (!await dbContext.LockTrackAsync(trackId, token))
                {
                    return WantedTrackAttachStatus.TrackNotFound;
                }

                await AttachInTransactionAsync(wantedTrackId, trackId, now, token);
                await transaction.CommitAsync(token);
                return WantedTrackAttachStatus.Attached;
            },
            cancellationToken);
    }

    public Task<int> AttachTracksWithTheirIdsAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        IExecutionStrategy strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(
            async token =>
            {
                await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(token);
                await dbContext.LockWantedTracksAsync(token);
                List<Guid> ids = await dbContext.WantedTracks
                    .Where(wanted => dbContext.Tracks.Any(track => track.Id == wanted.Id))
                    .OrderBy(wanted => wanted.Id)
                    .Select(wanted => wanted.Id)
                    .ToListAsync(token);
                int attached = 0;
                foreach (Guid id in ids)
                {
                    if (await dbContext.LockTrackAsync(id, token))
                    {
                        await AttachInTransactionAsync(id, id, now, token);
                        attached++;
                    }
                }

                await transaction.CommitAsync(token);
                return attached;
            },
            cancellationToken);
    }

    public async Task<int> AddMatchesAsync(
        IReadOnlyList<WantedTrackMatchRow> matches,
        CancellationToken cancellationToken = default)
    {
        if (matches.Count == 0)
        {
            return 0;
        }

        Guid[] wantedIds = [.. matches.Select(match => match.WantedTrackId)];
        Guid[] trackIds = [.. matches.Select(match => match.TrackId)];
        int[] scores = [.. matches.Select(match => match.Score)];
        DateTimeOffset[] times = [.. matches.Select(match => match.FoundAt)];

        // Pairs whose wanted song or track is gone in the meantime are left out.
        return await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO wanted_track_matches (wanted_track_id, track_id, score, found_at)
            SELECT found.wanted_track_id, found.track_id, found.score, found.found_at
            FROM unnest({wantedIds}, {trackIds}, {scores}, {times})
                AS found(wanted_track_id, track_id, score, found_at)
            WHERE EXISTS (SELECT 1 FROM wanted_tracks WHERE wanted_tracks.id = found.wanted_track_id)
                AND EXISTS (SELECT 1 FROM tracks WHERE tracks.id = found.track_id)
            ON CONFLICT (wanted_track_id, track_id) DO NOTHING
            """,
            cancellationToken);
    }

    public async Task<bool> DismissMatchAsync(
        Guid wantedTrackId,
        Guid trackId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        int changed = await dbContext.WantedTrackMatches
            .Where(match => match.WantedTrackId == wantedTrackId && match.TrackId == trackId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    match => match.DismissedAt,
                    match => match.DismissedAt ?? now),
                cancellationToken);
        return changed > 0;
    }

    public async Task<IReadOnlyDictionary<Guid, int>> CountMatchesOfTracksAsync(
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default)
    {
        if (trackIds.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        Guid[] ids = [.. trackIds.Distinct()];
        return await dbContext.WantedTrackMatches.AsNoTracking()
            .Where(match => ids.Contains(match.TrackId) && match.DismissedAt == null)
            .GroupBy(match => match.TrackId)
            .Select(group => new { TrackId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.TrackId, row => row.Count, cancellationToken);
    }

    public Task<bool> TrackExistsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Tracks.AnyAsync(track => track.Id == id, cancellationToken);
    }

    public Task<int> DeleteOrphansAsync(CancellationToken cancellationToken = default)
    {
        IExecutionStrategy strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(
            async token =>
            {
                await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(token);
                await dbContext.LockWantedTracksAsync(token);
                int deleted = await dbContext.WantedTracks
                    .Where(track => !dbContext.PlaylistEntries.Any(entry => entry.WantedTrackId == track.Id))
                    .ExecuteDeleteAsync(token);
                await transaction.CommitAsync(token);
                return deleted;
            },
            cancellationToken);
    }

    /// <summary>
    /// The wanted songs that a playlist still wants.
    /// </summary>
    private IQueryable<WantedTrack> Wanted()
    {
        return dbContext.WantedTracks.AsNoTracking()
            .Where(track => dbContext.PlaylistEntries.Any(entry => entry.WantedTrackId == track.Id));
    }

    private static async Task<IReadOnlyList<LibrarySongRow>> SongsAsync(
        IQueryable<Track> tracks,
        CancellationToken cancellationToken)
    {
        var rows = await tracks
            .OrderBy(track => track.Id)
            .Select(track => new
            {
                track.Id,
                track.Title,
                Artists = track.ArtistCredits
                    .OrderBy(credit => credit.Position)
                    .Select(credit => credit.Artist!.Name)
                    .ToList(),
                Album = track.Album == null ? null : track.Album.Title,
                track.Duration,
                track.HasAudio,
            })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(row => new LibrarySongRow(
            row.Id,
            row.Title,
            row.Artists,
            row.Album,
            row.Duration,
            row.HasAudio))];
    }

    /// <summary>
    /// The rows with the playlists that want them and their open possible matches, in their order.
    /// </summary>
    private async Task<IReadOnlyList<WantedTrackListItem>> WithDetailsAsync(
        IReadOnlyList<WantedTrackRow> rows,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. rows.Select(row => row.Id)];
        var wishes = await dbContext.PlaylistEntries.AsNoTracking()
            .Where(entry => entry.WantedTrackId != null && ids.Contains(entry.WantedTrackId.Value))
            .GroupBy(entry => new
            {
                WantedTrackId = entry.WantedTrackId!.Value,
                entry.Playlist!.UserId,
                UserName = entry.Playlist.User!.Name,
                entry.PlaylistId,
                PlaylistName = entry.Playlist.Name,
            })
            .Select(group => new
            {
                group.Key.WantedTrackId,
                group.Key.UserId,
                group.Key.UserName,
                group.Key.PlaylistId,
                group.Key.PlaylistName,
                AddedAt = group.Min(entry => entry.AddedAt),
            })
            .ToListAsync(cancellationToken);
        List<WantedTrackMatchRow> matches = await dbContext.WantedTrackMatches.AsNoTracking()
            .Where(match => ids.Contains(match.WantedTrackId) && match.DismissedAt == null)
            .OrderByDescending(match => match.Score)
            .ThenBy(match => match.TrackId)
            .Select(match => new WantedTrackMatchRow(match.WantedTrackId, match.TrackId, match.Score, match.FoundAt))
            .ToListAsync(cancellationToken);

        ILookup<Guid, WantedTrackWish> wishesById = wishes.ToLookup(
            row => row.WantedTrackId,
            row => new WantedTrackWish(row.UserId, row.UserName, row.PlaylistId, row.PlaylistName, row.AddedAt));
        ILookup<Guid, WantedTrackMatchRow> matchesById = matches.ToLookup(match => match.WantedTrackId);
        return [.. rows.Select(row => new WantedTrackListItem(
            row,
            [.. wishesById[row.Id]
                .OrderBy(wish => wish.AddedAt)
                .ThenBy(wish => wish.UserName, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(wish => wish.PlaylistId)],
            [.. matchesById[row.Id]]))];
    }

    /// <summary>
    /// Moves the entries of the wanted song to the track, marks their playlists as changed and removes the wanted
    /// song with its possible matches. Runs in the transaction of the caller, which holds the lock of the wanted songs
    /// and of the track.
    /// </summary>
    private async Task AttachInTransactionAsync(
        Guid wantedTrackId,
        Guid trackId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await dbContext.Playlists
            .Where(playlist => playlist.Entries.Any(entry => entry.WantedTrackId == wantedTrackId))
            .ExecuteUpdateAsync(setters => setters.SetProperty(playlist => playlist.UpdatedAt, now), cancellationToken);
        await dbContext.PlaylistEntries
            .Where(entry => entry.WantedTrackId == wantedTrackId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(entry => entry.TrackId, trackId)
                    .SetProperty(entry => entry.WantedTrackId, (Guid?)null),
                cancellationToken);
        await dbContext.WantedTracks
            .Where(track => track.Id == wantedTrackId)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
