using Microsoft.Extensions.Options;
using WaveMP.Core.Jobs.Definitions;
using WaveMP.Core.OnlineMetadata.Options;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;

namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// The periodic lookup of genres while it is switched on: every <see cref="GenreLookupOptions.Interval"/>, the first
/// time shortly after the start (<see cref="GenreLookupOptions.StartupDelay"/>); no schedule while it is off.
/// </summary>
public sealed class GenreLookupScheduleProvider(
    ISettingsSnapshot<OnlineMetadataSettings> settings,
    IOptions<GenreLookupOptions> options) : IJobScheduleProvider
{
    public string JobId => JobIds.GenreLookup;

    public JobSchedule? GetSchedule(JobScheduleReason reason)
    {
        if (!settings.Current.GenreLookupEnabled)
        {
            return null;
        }

        TimeSpan interval = options.Value.Interval > TimeSpan.Zero ? options.Value.Interval : TimeSpan.FromDays(1);
        return new JobSchedule(interval, reason == JobScheduleReason.Startup ? options.Value.StartupDelay : interval);
    }
}
