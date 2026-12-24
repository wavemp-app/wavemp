using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Extensions;
using WaveMP.Data.Projections;

namespace WaveMP.Data.Repositories;

internal sealed class LibraryImportRepository(WaveMpDbContext dbContext) : ILibraryImportRepository
{
    /// <summary>
    /// Time a large import may take to store its plays.
    /// </summary>
    private static readonly TimeSpan _commandTimeout = TimeSpan.FromMinutes(5);

    public async Task<IReadOnlyList<ImportedTrackStateRow>> ListTrackStatesAsync(
        Guid userId,
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default)
    {
        if (trackIds.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. trackIds.Distinct()];
        return await dbContext.Tracks.AsNoTracking()
            .Where(track => ids.Contains(track.Id))
            .Select(track => new ImportedTrackStateRow(
                track.Id,
                track.FirstSeenAt,
                dbContext.TrackRatings
                    .Where(rating => rating.UserId == userId && rating.TrackId == track.Id)
                    .Select(rating => (int?)rating.Rating)
                    .FirstOrDefault(),
                dbContext.PlayHistory.Count(entry =>
                    entry.UserId == userId && entry.TrackId == track.Id && entry.Imported)))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> ListPlaylistNamesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Playlists.AsNoTracking()
            .Where(playlist => playlist.UserId == userId)
            .Select(playlist => playlist.NormalizedName)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public async Task<LibraryImportChange> ApplyAsync(
        Guid userId,
        IReadOnlyList<ImportedTrackValues> tracks,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        DateTimeOffset updatedAt = now.ToUniversalTime();
        Guid[] all = [.. tracks.Select(track => track.TrackId).Distinct()];
        ImportedTrackValues[] rated = [.. tracks.Where(track => track.Rating is not null)];
        ImportedTrackValues[] played = [.. tracks.Where(track => track.PlayCount is not null)];
        ImportedTrackValues[] added = [.. tracks.Where(track => track.AddedAt is not null)];
        Guid[] ratingTracks = [.. rated.Select(track => track.TrackId)];
        int[] ratings = [.. rated.Select(track => track.Rating!.Value)];
        Guid[] playTracks = [.. played.Select(track => track.TrackId)];
        int[] playCounts = [.. played.Select(track => Math.Max(0, track.PlayCount!.Value))];
        DateTimeOffset[] playedAts = [.. played.Select(track => (track.LastPlayedAt ?? now).ToUniversalTime())];
        Guid[] dateTracks = [.. added.Select(track => track.TrackId)];
        DateTimeOffset[] addedAts = [.. added.Select(track => track.AddedAt!.Value.ToUniversalTime())];

        int? timeout = dbContext.Database.GetCommandTimeout();
        dbContext.Database.SetCommandTimeout(_commandTimeout);
        try
        {
            return await dbContext.InUserTransactionAsync(
                userId,
                async token =>
                {
                    // The lock keeps a scan from removing the tracks until the import is stored; the statements below
                    // skip the tracks that are gone already.
                    await dbContext.Database
                        .SqlQuery<Guid>(
                            $"""SELECT id AS "Value" FROM tracks WHERE id = ANY({all}) FOR KEY SHARE""")
                        .ToListAsync(token);

                    int ratingCount = ratingTracks.Length == 0 ? 0 : await dbContext.Database.ExecuteSqlAsync(
                        $"""
                        INSERT INTO track_ratings (user_id, track_id, rating, updated_at)
                        SELECT {userId}, item.track_id, item.rating, {updatedAt}
                        FROM unnest({ratingTracks}, {ratings}) AS item(track_id, rating)
                        JOIN tracks ON tracks.id = item.track_id
                        ON CONFLICT (user_id, track_id) DO NOTHING
                        """,
                        token);

                    int playCount = 0;
                    if (playTracks.Length > 0)
                    {
                        await dbContext.Database.ExecuteSqlAsync(
                            $"""
                            DELETE FROM play_history
                            WHERE user_id = {userId} AND imported AND track_id = ANY({playTracks})
                            """,
                            token);
                        playCount = await dbContext.Database.ExecuteSqlAsync(
                            $"""
                            INSERT INTO play_history (id, user_id, track_id, played_at, imported)
                            SELECT uuidv7(), {userId}, item.track_id, item.played_at, TRUE
                            FROM unnest({playTracks}, {playCounts}, {playedAts})
                                AS item(track_id, play_count, played_at)
                            JOIN tracks ON tracks.id = item.track_id
                            CROSS JOIN LATERAL generate_series(1, item.play_count) AS play(number)
                            """,
                            token);
                    }

                    int dateCount = dateTracks.Length == 0 ? 0 : await dbContext.Database.ExecuteSqlAsync(
                        $"""
                        UPDATE tracks SET first_seen_at = item.added_at
                        FROM unnest({dateTracks}, {addedAts}) AS item(track_id, added_at)
                        WHERE tracks.id = item.track_id AND item.added_at < tracks.first_seen_at
                        """,
                        token);
                    return new LibraryImportChange(ratingCount, playCount, dateCount);
                },
                cancellationToken);
        }
        finally
        {
            dbContext.Database.SetCommandTimeout(timeout);
        }
    }
}
