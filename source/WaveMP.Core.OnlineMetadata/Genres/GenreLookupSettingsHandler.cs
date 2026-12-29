using Microsoft.Extensions.Logging;
using WaveMP.Core.Jobs.Definitions;
using WaveMP.Core.Jobs.Schedulers;
using WaveMP.Core.Jobs.Services;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Handlers;
using WaveMP.Data.Entities;

namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// Follows the switch of the lookup of genres: plans or removes the periodic run, and starts a run at once when the
/// admin switches the lookup on, so the library is looked up without waiting for the schedule.
/// </summary>
internal sealed class GenreLookupSettingsHandler(
    IJobScheduler scheduler,
    IJobService jobs,
    ILogger<GenreLookupSettingsHandler> logger) : ISettingsChangeHandler<OnlineMetadataSettings>
{
    public async ValueTask OnSettingsChangedAsync(
        OnlineMetadataSettings previous,
        OnlineMetadataSettings current,
        CancellationToken cancellationToken)
    {
        if (previous.GenreLookupEnabled == current.GenreLookupEnabled)
        {
            return;
        }

        await scheduler.RescheduleAsync(JobIds.GenreLookup, cancellationToken);
        if (!current.GenreLookupEnabled)
        {
            return;
        }

        JobRunStartResult started = await jobs.StartRunAsync(
            new JobRunRequest(JobIds.GenreLookup, JobRunTrigger.Settings),
            cancellationToken);
        if (!started.IsSuccess)
        {
            logger.LogDebug("The genres are not looked up after switching the lookup on: {Reason}", started.Error);
        }
    }
}
