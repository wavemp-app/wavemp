using Microsoft.Extensions.Options;
using WaveMP.Core.Jobs.Definitions;
using WaveMP.Core.Trash.Options;

namespace WaveMP.Core.Trash.Jobs;

/// <summary>
/// The periodic clean-up of the trash: every <see cref="TrashOptions.Interval"/>, the first time shortly after the
/// start (<see cref="TrashOptions.StartupDelay"/>), so files whose time ran out while the service was stopped go soon.
/// </summary>
public sealed class TrashCleanupScheduleProvider(IOptions<TrashOptions> options) : IJobScheduleProvider
{
    public string JobId => JobIds.TrashCleanup;

    public JobSchedule? GetSchedule(JobScheduleReason reason)
    {
        TimeSpan interval = options.Value.Interval;
        return new JobSchedule(interval, reason == JobScheduleReason.Startup ? options.Value.StartupDelay : interval);
    }
}
