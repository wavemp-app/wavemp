using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Jobs.Definitions;
using WaveMP.Core.Jobs.Runs;
using WaveMP.Core.Metadata.Files;
using WaveMP.Core.Metadata.Sources;
using WaveMP.Core.Organizing.Files;
using WaveMP.Core.Organizing.Operations;
using WaveMP.Core.Organizing.Options;
using WaveMP.Core.Organizing.Previews;
using WaveMP.Core.Scanning.Options;
using WaveMP.Core.Scanning.Writers;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Services;
using WaveMP.Core.Settings.Templates;
using WaveMP.Core.Streaming.Usages;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Organizing.Automatic;

/// <summary>
/// One round of automatic organizing: takes the songs of the queue whose delay is over and moves the files of those
/// that are free to the place of the layout template, as an organize operation of the kind
/// <see cref="OrganizeOperationKind.Automatic"/> that appears in the log and can be undone. A song that plays, is
/// streamed or transcoded, whose media folder cannot be written, or that waits for another operation or a scan stays in
/// the queue with the reason. A song whose move has a conflict is never moved: it leaves the queue and is listed by the
/// library check. The run uses the same rules as the runs an admin confirms (<see cref="IOrganizeExecutor"/>): every
/// file checked again, never a file replaced, every step written to the database before it happens.
/// </summary>
internal sealed class AutoOrganizeProcessor(
    IAutoOrganizeRepository queue,
    IOrganizeRepository repository,
    IOrganizingSettingsService organizingSettings,
    IMediaSourceCatalog sources,
    IMediaWriteProbe writeProbe,
    IFileWriteAccess writeAccess,
    ITrackUsageService usages,
    IOrganizeExecutor executor,
    IJobRunTracker tracker,
    LibraryMaintenanceLock maintenanceLock,
    IOptions<OrganizeOptions> options,
    IOptions<ScanOptions> scanOptions,
    TimeProvider timeProvider,
    ILogger<AutoOrganizeProcessor> logger)
{
    /// <summary>
    /// The states of items whose move failed when the run reached them.
    /// </summary>
    private static readonly OrganizeItemStatus[] _failedStatuses =
        [OrganizeItemStatus.Failed, OrganizeItemStatus.RolledBack];

    public async Task<AutoOrganizeRound> ProcessAsync(CancellationToken cancellationToken = default)
    {
        OrganizingSettings settings = await organizingSettings.GetAsync(cancellationToken);
        if (!settings.AutomaticOrganizing)
        {
            return AutoOrganizeRound.Idle(null);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        int batchSize = Math.Max(1, options.Value.AutomaticBatchSize);
        IReadOnlyList<AutoOrganizeEntry> due = await queue.ListDueAsync(now, batchSize, cancellationToken);
        if (due.Count == 0)
        {
            return AutoOrganizeRound.Idle(await queue.FindNextDueAtAsync(now, cancellationToken));
        }

        DateTimeOffset retryAt = now + RetryInterval();
        if (await IsBusyAsync(cancellationToken))
        {
            await WaitAsync(due, AutoOrganizeWaitReason.Busy, now, cancellationToken);
            return new AutoOrganizeRound(retryAt, 0, 0, 0, due.Count);
        }

        if (LayoutTemplateSyntax.Parse(settings.LayoutTemplate).Template is not { } template)
        {
            await WaitAsync(due, AutoOrganizeWaitReason.TemplateInvalid, now, cancellationToken);
            return new AutoOrganizeRound(retryAt, 0, 0, 0, due.Count);
        }

        var entries = due.ToDictionary(entry => entry.TrackId);
        List<AutoOrganizeEntry> waiting = [];
        IReadOnlyDictionary<Guid, TrackUsageKind> used = await usages.GetUsagesAsync(
            entries.Keys,
            cancellationToken);
        foreach (IGrouping<TrackUsageKind, KeyValuePair<Guid, TrackUsageKind>> group in used.GroupBy(use => use.Value))
        {
            AutoOrganizeEntry[] inUse = [.. group.Select(use => entries[use.Key])];
            await WaitAsync(inUse, ReasonOf(group.Key), now, cancellationToken);
            waiting.AddRange(inUse);
        }

        IReadOnlyList<OrganizeSongRow> songs = await repository.GetSongsAsync(
            [.. entries.Keys.Where(trackId => !used.ContainsKey(trackId))],
            cancellationToken);
        HashSet<Guid> found = [.. songs.Select(song => song.TrackId)];

        // Songs removed from the library meanwhile leave the queue.
        await queue.RemoveAsync(
            [.. entries.Values.Where(entry => !used.ContainsKey(entry.TrackId) && !found.Contains(entry.TrackId))],
            cancellationToken);

        HashSet<Guid> usable = [];
        List<OrganizeSongRow> plannable = [];
        foreach (IGrouping<Guid, OrganizeSongRow> source in songs.GroupBy(song => song.SourceId))
        {
            AutoOrganizeWaitReason? reason = StateOf(source.Key);
            if (reason is { } wait)
            {
                AutoOrganizeEntry[] blocked = [.. source.Select(song => entries[song.TrackId])];
                await WaitAsync(blocked, wait, now, cancellationToken);
                waiting.AddRange(blocked);
                continue;
            }

            usable.Add(source.Key);
            plannable.AddRange(source);
        }

        Plan plan = PlanMoves(plannable, template, usable, settings);
        Dictionary<Guid, OrganizeConflict> conflicts = new(plan.Conflicts);
        await RemoveUnchangedAsync(plan.Unchanged, entries, cancellationToken);

        int moved = 0;
        if (plan.Movable.Count > 0)
        {
            (moved, IReadOnlyDictionary<Guid, OrganizeConflict> failed) = await MoveAsync(
                plan.Movable,
                template,
                usable,
                settings,
                entries,
                cancellationToken);
            foreach ((Guid trackId, OrganizeConflict conflict) in failed)
            {
                conflicts[trackId] = conflict;
            }
        }

        if (conflicts.Count > 0)
        {
            await queue.RecordConflictsAsync(conflicts, now, CancellationToken.None);
            await queue.RemoveAsync([.. conflicts.Keys.Select(trackId => entries[trackId])], CancellationToken.None);
            logger.LogWarning(
                "Automatic organizing left {Count} songs where they are because of conflicts; the library check lists "
                    + "them",
                conflicts.Count);
        }

        // More songs may be due: the next round runs at once unless every song of the full batch waits, otherwise when
        // the next one is due or after the retry interval for those that wait.
        DateTimeOffset? next = due.Count >= batchSize && waiting.Count < due.Count
            ? now
            : await queue.FindNextDueAtAsync(now, CancellationToken.None);
        if (waiting.Count > 0 && (next is null || next > retryAt))
        {
            next = retryAt;
        }

        return new AutoOrganizeRound(next, moved, plan.Unchanged.Count, conflicts.Count, waiting.Count);
    }

    /// <summary>
    /// Whether an operation is queued or running, the organize job plans a preview or a scan holds the library.
    /// </summary>
    private async Task<bool> IsBusyAsync(CancellationToken cancellationToken)
    {
        return maintenanceLock.IsHeld
            || tracker.GetState(JobIds.LibraryOrganize) != JobActivityState.Idle
            || await repository.FindActiveOperationIdAsync(cancellationToken) is not null;
    }

    /// <summary>
    /// Plans where the songs go, to find those already in place and those with a conflict. Nothing is stored.
    /// </summary>
    private Plan PlanMoves(
        IReadOnlyList<OrganizeSongRow> songs,
        LayoutTemplate template,
        IReadOnlySet<Guid> usable,
        OrganizingSettings settings)
    {
        OrganizePlanner planner = NewPlanner(Guid.Empty, template, usable, settings);
        IReadOnlyList<OrganizeItem> items = planner.PlanSongs(Planned(songs), skipUnchanged: true);
        var byTrack = items
            .Where(item => item.TrackId is not null)
            .ToDictionary(item => item.TrackId!.Value);
        Dictionary<Guid, OrganizeConflict> conflicts = [];
        List<Guid> unchanged = [];
        List<OrganizeSongRow> movable = [];
        foreach (OrganizeSongRow song in songs)
        {
            if (!byTrack.TryGetValue(song.TrackId, out OrganizeItem? item))
            {
                unchanged.Add(song.TrackId);
            }
            else if (item.Conflict is { } conflict)
            {
                conflicts[song.TrackId] = conflict;
            }
            else
            {
                movable.Add(song);
            }
        }

        return new Plan(movable, unchanged, conflicts);
    }

    /// <summary>
    /// Plans the songs again without those with a conflict (so the files of an album folder only follow when all its
    /// songs move), stores the operation and runs it. Returns how many songs moved and the conflicts of songs whose
    /// move failed when it ran; songs the run did not reach stay in the queue.
    /// </summary>
    private async Task<(int Moved, IReadOnlyDictionary<Guid, OrganizeConflict> Failed)> MoveAsync(
        IReadOnlyList<OrganizeSongRow> songs,
        LayoutTemplate template,
        IReadOnlySet<Guid> usable,
        OrganizingSettings settings,
        IReadOnlyDictionary<Guid, AutoOrganizeEntry> entries,
        CancellationToken cancellationToken)
    {
        var operationId = Guid.CreateVersion7();
        OrganizePlanner planner = NewPlanner(operationId, template, usable, settings);
        List<OrganizeItem> items = [.. planner.PlanSongs(Planned(songs), skipUnchanged: true)];
        List<OrganizeFolderRow> folders = [];
        foreach (IGrouping<Guid, (Guid SourceId, string DirectoryPath)> source in planner.SourceFolders
            .GroupBy(folder => folder.SourceId))
        {
            folders.AddRange(await repository.GetFoldersAsync(
                source.Key,
                [.. source.Select(folder => folder.DirectoryPath)],
                cancellationToken));
        }

        items.AddRange(planner.PlanFolderFiles(folders));
        Dictionary<Guid, OrganizeConflict> failed = [];
        foreach (OrganizeItem item in items.Where(item => item.Conflict is not null && item.TrackId is not null))
        {
            failed[item.TrackId!.Value] = item.Conflict!.Value;
        }

        items.RemoveAll(item => item.Conflict is not null);
        if (items.Count == 0)
        {
            return (0, failed);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        OrganizeOperation operation = new()
        {
            Id = operationId,
            Kind = OrganizeOperationKind.Automatic,
            Status = OrganizeOperationStatus.Queued,
            Template = settings.LayoutTemplate,
            DisplayTitle = songs.Count == 1 ? songs[0].Title : null,
            CreatedAt = FileFingerprint.Truncate(now),
            PreviewedAt = FileFingerprint.Truncate(now),
            Items = items,
            TotalItems = items.Count,
            WarningItems = items.Count(item => item.Warnings.Count > 0),
        };
        await repository.AddOperationAsync(operation, cancellationToken);
        logger.LogInformation(
            "Automatic organizing moves {Count} songs in the organize operation {OperationId}",
            songs.Count,
            operationId);
        await executor.RunAsync(operationId, null, cancellationToken);

        List<AutoOrganizeEntry> done = [];
        foreach (OrganizeItem item in await repository.ListItemsByStatusAsync(
            operationId,
            OrganizeItemStatus.Done,
            CancellationToken.None))
        {
            if (item.TrackId is { } trackId && entries.TryGetValue(trackId, out AutoOrganizeEntry? entry))
            {
                done.Add(entry);
            }
        }

        foreach (OrganizeItemStatus status in _failedStatuses)
        {
            foreach (OrganizeItem item in await repository.ListItemsByStatusAsync(
                operationId,
                status,
                CancellationToken.None))
            {
                if (item.TrackId is { } trackId)
                {
                    failed[trackId] = item.Conflict ?? OrganizeConflict.ChangedSince;
                }
            }
        }

        await queue.RemoveAsync(done, CancellationToken.None);
        return (done.Count, failed);
    }

    private async Task RemoveUnchangedAsync(
        IReadOnlyList<Guid> unchanged,
        IReadOnlyDictionary<Guid, AutoOrganizeEntry> entries,
        CancellationToken cancellationToken)
    {
        if (unchanged.Count == 0)
        {
            return;
        }

        // In place: nothing to move, and a conflict recorded before is solved.
        await queue.ClearConflictsAsync(unchanged, cancellationToken);
        await queue.RemoveAsync([.. unchanged.Select(trackId => entries[trackId])], cancellationToken);
    }

    private OrganizePlanner NewPlanner(
        Guid operationId,
        LayoutTemplate template,
        IReadOnlySet<Guid> usable,
        OrganizingSettings settings)
    {
        return new OrganizePlanner(
            operationId,
            template,
            scanOptions.Value.MaxPathBytes,
            new OrganizeDisk(sources, writeAccess),
            usable,
            TitleCleaningModes.Of(settings));
    }

    private static IEnumerable<PlannedSong> Planned(IEnumerable<OrganizeSongRow> songs)
    {
        return songs
            .OrderBy(song => song.TrackId)
            .Select(song => new PlannedSong(song, OrganizePreviewService.ValuesOf(song)));
    }

    /// <summary>
    /// Why the songs of a media source cannot move; <c>null</c> if it can be organized.
    /// </summary>
    private AutoOrganizeWaitReason? StateOf(Guid sourceId)
    {
        if (sources.Find(sourceId) is not { IsActive: true } source)
        {
            return AutoOrganizeWaitReason.MediaUnavailable;
        }

        return writeProbe.Probe(source.RootPath) switch
        {
            MediaFolderState.Writable => null,
            MediaFolderState.ReadOnly => AutoOrganizeWaitReason.MediaReadOnly,
            _ => AutoOrganizeWaitReason.MediaUnavailable,
        };
    }

    private static AutoOrganizeWaitReason ReasonOf(TrackUsageKind kind)
    {
        return kind switch
        {
            TrackUsageKind.Playing => AutoOrganizeWaitReason.Playing,
            TrackUsageKind.Transcoding => AutoOrganizeWaitReason.Transcoding,
            _ => AutoOrganizeWaitReason.Streaming,
        };
    }

    private Task WaitAsync(
        IReadOnlyCollection<AutoOrganizeEntry> entries,
        AutoOrganizeWaitReason reason,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        return queue.SetWaitAsync([.. entries.Select(entry => entry.TrackId)], reason, now, cancellationToken);
    }

    private TimeSpan RetryInterval()
    {
        TimeSpan interval = options.Value.AutomaticRetryInterval;
        return interval > TimeSpan.Zero ? interval : TimeSpan.FromSeconds(1);
    }

    /// <summary>
    /// The songs that can move, those in place already and those with a conflict.
    /// </summary>
    private sealed record Plan(
        IReadOnlyList<OrganizeSongRow> Movable,
        IReadOnlyList<Guid> Unchanged,
        IReadOnlyDictionary<Guid, OrganizeConflict> Conflicts);
}
