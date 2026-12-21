using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

internal sealed class AutoOrganizeRepository(WaveMpDbContext dbContext) : IAutoOrganizeRepository
{
    /// <summary>
    /// Ids sent to the database at once.
    /// </summary>
    private const int BatchSize = 1000;

    public async Task<int> EnqueueAsync(
        IReadOnlyCollection<Guid> trackIds,
        AutoOrganizeTrigger trigger,
        DateTimeOffset changedAt,
        DateTimeOffset dueAt,
        CancellationToken cancellationToken = default)
    {
        string triggerName = trigger.ToString();
        int queued = 0;
        foreach (Guid[] batch in trackIds.Distinct().Chunk(BatchSize))
        {
            // One statement per batch, so a song queued twice at the same time keeps one entry with the later time.
            queued += await dbContext.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO auto_organize_queue (track_id, trigger, queued_at, changed_at, due_at)
                SELECT id, {triggerName}, {changedAt}, {changedAt}, {dueAt} FROM tracks WHERE id = ANY({batch})
                ON CONFLICT (track_id) DO UPDATE SET trigger = EXCLUDED.trigger,
                    changed_at = GREATEST(auto_organize_queue.changed_at, EXCLUDED.changed_at),
                    due_at = GREATEST(auto_organize_queue.due_at, EXCLUDED.due_at), wait_reason = NULL
                """,
                cancellationToken);
        }

        return queued;
    }

    public async Task<IReadOnlyList<Guid>> ListAlbumTrackIdsAsync(
        Guid albumId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Tracks.AsNoTracking()
            .Where(track => track.AlbumId == albumId)
            .OrderBy(track => track.Id)
            .Select(track => track.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<Page<AutoOrganizeEntryRow>> ListAsync(
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return dbContext.AutoOrganizeQueue.AsNoTracking()
            .OrderBy(entry => entry.DueAt)
            .ThenBy(entry => entry.TrackId)
            .Select(entry => new AutoOrganizeEntryRow(
                entry.TrackId,
                entry.Track!.Title,
                entry.Track.ArtistId,
                entry.Track.Artist != null ? entry.Track.Artist.Name : null,
                entry.Track.SourceId,
                entry.Track.Source!.Name,
                entry.Track.DirectoryPath,
                entry.Track.BaseName,
                entry.Trigger,
                entry.QueuedAt,
                entry.ChangedAt,
                entry.DueAt,
                entry.WaitReason,
                entry.CheckedAt))
            .ToPageAsync(offset, limit, cancellationToken);
    }

    public async Task<IReadOnlyList<AutoOrganizeEntry>> ListDueAsync(
        DateTimeOffset now,
        int count,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.AutoOrganizeQueue.AsNoTracking()
            .Where(entry => entry.DueAt <= now)
            .OrderBy(entry => entry.CheckedAt != null)
            .ThenBy(entry => entry.CheckedAt)
            .ThenBy(entry => entry.DueAt)
            .ThenBy(entry => entry.TrackId)
            .Take(count)
            .ToListAsync(cancellationToken);
    }

    public async Task<DateTimeOffset?> FindNextDueAtAsync(
        DateTimeOffset after,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.AutoOrganizeQueue.AsNoTracking()
            .Where(entry => entry.DueAt > after)
            .OrderBy(entry => entry.DueAt)
            .Select(entry => (DateTimeOffset?)entry.DueAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task SetWaitAsync(
        IReadOnlyCollection<Guid> trackIds,
        AutoOrganizeWaitReason reason,
        DateTimeOffset checkedAt,
        CancellationToken cancellationToken = default)
    {
        foreach (Guid[] batch in trackIds.Distinct().Chunk(BatchSize))
        {
            await dbContext.AutoOrganizeQueue
                .Where(entry => batch.Contains(entry.TrackId))
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(entry => entry.WaitReason, reason)
                        .SetProperty(entry => entry.CheckedAt, checkedAt),
                    cancellationToken);
        }
    }

    public async Task<int> RemoveAsync(
        IReadOnlyCollection<AutoOrganizeEntry> entries,
        CancellationToken cancellationToken = default)
    {
        int removed = 0;
        foreach (IGrouping<DateTimeOffset, AutoOrganizeEntry> group in entries.GroupBy(entry => entry.ChangedAt))
        {
            DateTimeOffset changedAt = group.Key;
            foreach (Guid[] batch in group.Select(entry => entry.TrackId).Distinct().Chunk(BatchSize))
            {
                removed += await dbContext.AutoOrganizeQueue
                    .Where(entry => batch.Contains(entry.TrackId) && entry.ChangedAt == changedAt)
                    .ExecuteDeleteAsync(cancellationToken);
            }
        }

        return removed;
    }

    public Task<int> ClearAsync(CancellationToken cancellationToken = default)
    {
        return dbContext.AutoOrganizeQueue.ExecuteDeleteAsync(cancellationToken);
    }

    public async Task RecordConflictsAsync(
        IReadOnlyDictionary<Guid, OrganizeConflict> conflicts,
        DateTimeOffset detectedAt,
        CancellationToken cancellationToken = default)
    {
        if (conflicts.Count == 0)
        {
            return;
        }

        dbContext.ChangeTracker.Clear();
        Guid[] trackIds = [.. conflicts.Keys];
        List<LibraryIssue> existing = await dbContext.LibraryIssues
            .Where(issue => issue.Type == LibraryIssueType.OrganizeConflict
                && issue.TrackId != null
                && trackIds.Contains(issue.TrackId.Value))
            .ToListAsync(cancellationToken);
        HashSet<Guid> tracks = [.. await dbContext.Tracks
            .Where(track => trackIds.Contains(track.Id))
            .Select(track => track.Id)
            .ToListAsync(cancellationToken)];
        var byTrack = existing
            .GroupBy(issue => issue.TrackId!.Value)
            .ToDictionary(group => group.Key, group => group.First());
        foreach ((Guid trackId, OrganizeConflict conflict) in conflicts)
        {
            if (byTrack.TryGetValue(trackId, out LibraryIssue? issue))
            {
                issue.OrganizeConflict = conflict;
            }
            else if (tracks.Contains(trackId))
            {
                dbContext.LibraryIssues.Add(new LibraryIssue
                {
                    Id = Guid.CreateVersion7(),
                    Type = LibraryIssueType.OrganizeConflict,
                    TrackId = trackId,
                    OrganizeConflict = conflict,
                    DetectedAt = detectedAt,
                });
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.ChangeTracker.Clear();
    }

    public async Task ClearConflictsAsync(
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default)
    {
        foreach (Guid[] batch in trackIds.Distinct().Chunk(BatchSize))
        {
            await dbContext.LibraryIssues
                .Where(issue => issue.Type == LibraryIssueType.OrganizeConflict
                    && issue.TrackId != null
                    && batch.Contains(issue.TrackId.Value))
                .ExecuteDeleteAsync(cancellationToken);
        }
    }
}
