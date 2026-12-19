using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

internal sealed class TrackDuplicateRepository(WaveMpDbContext dbContext) : ITrackDuplicateRepository
{
    public Task<TrackDuplicateRow?> FindAsync(Guid trackId, CancellationToken cancellationToken = default)
    {
        return Rows(dbContext.Tracks.AsNoTracking().Where(track => track.Id == trackId))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Page<TrackDuplicateRow>> ListDuplicatesAsync(
        Guid trackId,
        TimeSpan tolerance,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var track = await dbContext.Tracks.AsNoTracking()
            .Where(entry => entry.Id == trackId)
            .Select(entry => new { entry.SourceId, entry.ArtistId, entry.NormalizedTitle, entry.Duration })
            .FirstOrDefaultAsync(cancellationToken);
        if (track is not { ArtistId: { } artistId, Duration: { } duration } || track.NormalizedTitle.Length == 0)
        {
            return new Page<TrackDuplicateRow>([], offset, limit, 0);
        }

        TimeSpan? shortest = duration - tolerance;
        TimeSpan? longest = duration + tolerance;
        IQueryable<Track> duplicates = dbContext.Tracks.AsNoTracking()
            .Where(other => other.Id != trackId
                && other.SourceId == track.SourceId
                && other.ArtistId == artistId
                && other.NormalizedTitle == track.NormalizedTitle
                && other.Duration >= shortest
                && other.Duration <= longest
                && !dbContext.TrackDistinctions.Any(distinction =>
                    (distinction.FirstTrackId == trackId && distinction.SecondTrackId == other.Id)
                    || (distinction.SecondTrackId == trackId && distinction.FirstTrackId == other.Id)))
            .OrderBy(other => other.Title)
            .ThenBy(other => other.DirectoryPath)
            .ThenBy(other => other.BaseName)
            .ThenBy(other => other.Id);
        return await Rows(duplicates).ToPageAsync(offset, limit, cancellationToken);
    }

    public async Task<Page<TrackDuplicateRow>> ListDistinctionsAsync(
        Guid trackId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.TrackDistinctions.AsNoTracking()
            .Where(distinction => distinction.FirstTrackId == trackId || distinction.SecondTrackId == trackId)
            .Select(distinction => new
            {
                distinction.Origin,
                distinction.CreatedAt,
                Other = distinction.FirstTrackId == trackId ? distinction.SecondTrack! : distinction.FirstTrack!,
            })
            .OrderByDescending(item => item.CreatedAt)
            .ThenBy(item => item.Other.Id)
            .Select(item => new TrackDuplicateRow(
                item.Other.Id,
                item.Other.Title,
                item.Other.Artist != null ? item.Other.Artist.Name : null,
                item.Other.Album != null ? item.Other.Album.Title : null,
                item.Other.Duration,
                item.Other.HasAudio,
                item.Other.HasVideo,
                item.Other.DirectoryPath,
                item.Other.BaseName,
                item.Origin,
                item.CreatedAt))
            .ToPageAsync(offset, limit, cancellationToken);
    }

    public async Task<IReadOnlyList<(Guid FirstTrackId, Guid SecondTrackId)>> ListDistinctionPairsAsync(
        CancellationToken cancellationToken = default)
    {
        var pairs = await dbContext.TrackDistinctions.AsNoTracking()
            .Select(distinction => new { distinction.FirstTrackId, distinction.SecondTrackId })
            .ToListAsync(cancellationToken);
        return [.. pairs.Select(pair => (pair.FirstTrackId, pair.SecondTrackId))];
    }

    public async Task<bool> AddDistinctionAsync(
        Guid trackId,
        Guid otherTrackId,
        TrackDistinctionOrigin origin,
        DateTimeOffset createdAt,
        CancellationToken cancellationToken = default)
    {
        (Guid first, Guid second) = TrackDistinction.Order(trackId, otherTrackId);
        string originName = origin.ToString();
        int added = await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO track_distinctions (first_track_id, second_track_id, origin, created_at)
            VALUES ({first}, {second}, {originName}, {createdAt})
            ON CONFLICT DO NOTHING
            """,
            cancellationToken);
        await RemoveDuplicateIssuesAsync(dbContext, [trackId, otherTrackId], cancellationToken);
        return added > 0;
    }

    public async Task<bool> RemoveDistinctionAsync(
        Guid trackId,
        Guid otherTrackId,
        CancellationToken cancellationToken = default)
    {
        (Guid first, Guid second) = TrackDistinction.Order(trackId, otherTrackId);
        return await dbContext.TrackDistinctions
            .Where(distinction => distinction.FirstTrackId == first && distinction.SecondTrackId == second)
            .ExecuteDeleteAsync(cancellationToken) > 0;
    }

    /// <summary>
    /// Removes the problems "possible duplicate" of the library check that name one of the songs as the song and
    /// another one of them as its duplicate; the next check finds the remaining ones again.
    /// </summary>
    internal static Task<int> RemoveDuplicateIssuesAsync(
        WaveMpDbContext dbContext,
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. trackIds.Distinct()];
        return dbContext.LibraryIssues
            .Where(issue => issue.Type == LibraryIssueType.PossibleDuplicate
                && issue.TrackId != null
                && ids.Contains(issue.TrackId.Value)
                && (issue.RelatedTrackId == null || ids.Contains(issue.RelatedTrackId.Value)))
            .ExecuteDeleteAsync(cancellationToken);
    }

    private static IQueryable<TrackDuplicateRow> Rows(IQueryable<Track> tracks)
    {
        return tracks.Select(track => new TrackDuplicateRow(
            track.Id,
            track.Title,
            track.Artist != null ? track.Artist.Name : null,
            track.Album != null ? track.Album.Title : null,
            track.Duration,
            track.HasAudio,
            track.HasVideo,
            track.DirectoryPath,
            track.BaseName,
            null,
            null));
    }
}
