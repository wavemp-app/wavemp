using Microsoft.Extensions.Options;
using WaveMP.Core.Organizing.Options;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Services;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Organizing.Automatic;

internal sealed class AutoOrganizeService(
    IAutoOrganizeRepository repository,
    IOrganizingSettingsService organizingSettings,
    AutoOrganizeSignal signal,
    IOptions<OrganizeOptions> options,
    TimeProvider timeProvider) : IAutoOrganizeService
{
    public async Task<int> EnqueueAsync(
        IReadOnlyCollection<Guid> trackIds,
        AutoOrganizeTrigger trigger,
        CancellationToken cancellationToken = default)
    {
        if (trackIds.Count == 0 || !(await organizingSettings.GetAsync(cancellationToken)).AutomaticOrganizing)
        {
            return 0;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        TimeSpan delay = options.Value.AutomaticDelay > TimeSpan.Zero ? options.Value.AutomaticDelay : TimeSpan.Zero;
        int queued = await repository.EnqueueAsync(trackIds, trigger, now, now + delay, cancellationToken);
        if (queued > 0)
        {
            signal.Notify();
        }

        return queued;
    }

    public async Task<int> EnqueueAlbumAsync(
        Guid albumId,
        AutoOrganizeTrigger trigger,
        CancellationToken cancellationToken = default)
    {
        if (!(await organizingSettings.GetAsync(cancellationToken)).AutomaticOrganizing)
        {
            return 0;
        }

        IReadOnlyList<Guid> trackIds = await repository.ListAlbumTrackIdsAsync(albumId, cancellationToken);
        return await EnqueueAsync(trackIds, trigger, cancellationToken);
    }

    public async Task<Page<AutoOrganizeQueueItem>> ListAsync(
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        OrganizingSettings settings = await organizingSettings.GetAsync(cancellationToken);
        Page<AutoOrganizeEntryRow> page = await repository.ListAsync(offset, limit, cancellationToken);
        DateTimeOffset now = timeProvider.GetUtcNow();
        return new Page<AutoOrganizeQueueItem>(
            [.. page.Items.Select(entry => new AutoOrganizeQueueItem(
                entry,
                WaitOf(entry, settings.AutomaticOrganizing, now)))],
            page.Offset,
            page.Limit,
            page.Total);
    }

    public Task<int> ClearAsync(CancellationToken cancellationToken = default)
    {
        return repository.ClearAsync(cancellationToken);
    }

    /// <summary>
    /// Why a song waits: the setting is off, the delay after its last change runs, or what kept the last attempt from
    /// moving it; otherwise it is ready.
    /// </summary>
    internal static AutoOrganizeWait WaitOf(AutoOrganizeEntryRow entry, bool enabled, DateTimeOffset now)
    {
        if (!enabled)
        {
            return AutoOrganizeWait.Disabled;
        }

        if (entry.DueAt > now)
        {
            return AutoOrganizeWait.Delay;
        }

        return entry.WaitReason switch
        {
            AutoOrganizeWaitReason.Playing => AutoOrganizeWait.Playing,
            AutoOrganizeWaitReason.Streaming => AutoOrganizeWait.Streaming,
            AutoOrganizeWaitReason.Transcoding => AutoOrganizeWait.Transcoding,
            AutoOrganizeWaitReason.Busy => AutoOrganizeWait.Busy,
            AutoOrganizeWaitReason.MediaReadOnly => AutoOrganizeWait.MediaReadOnly,
            AutoOrganizeWaitReason.MediaUnavailable => AutoOrganizeWait.MediaUnavailable,
            AutoOrganizeWaitReason.TemplateInvalid => AutoOrganizeWait.TemplateInvalid,
            _ => AutoOrganizeWait.Ready,
        };
    }
}
