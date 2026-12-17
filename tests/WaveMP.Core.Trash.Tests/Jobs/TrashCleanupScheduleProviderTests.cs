using AwesomeAssertions;
using WaveMP.Core.Jobs.Definitions;
using WaveMP.Core.Trash.Jobs;
using WaveMP.Core.Trash.Options;

namespace WaveMP.Core.Trash.Tests.Jobs;

[TestFixture]
public class TrashCleanupScheduleProviderTests
{
    [Test]
    public void GetSchedule_AfterTheStart_RunsSoonAndThenEverySixHours()
    {
        TrashCleanupScheduleProvider provider = new(Microsoft.Extensions.Options.Options.Create(new TrashOptions()));

        JobSchedule startup = provider.GetSchedule(JobScheduleReason.Startup)!;
        JobSchedule changed = provider.GetSchedule(JobScheduleReason.SettingsChanged)!;

        provider.JobId.Should().Be(JobIds.TrashCleanup);
        startup.Should().Be(new JobSchedule(TimeSpan.FromHours(6), TimeSpan.FromMinutes(5)));
        changed.Should().Be(new JobSchedule(TimeSpan.FromHours(6), TimeSpan.FromHours(6)));
    }
}
