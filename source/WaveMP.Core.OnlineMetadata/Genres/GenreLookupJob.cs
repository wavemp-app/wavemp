using Quartz;

namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// Looks up the missing genres of the library as background job: periodically while the lookup is switched on (see
/// <see cref="GenreLookupScheduleProvider"/>), when it is switched on and when an admin starts it, e.g. from the
/// review inbox. Never runs in parallel to itself; the result becomes part of the run history.
/// </summary>
[DisallowConcurrentExecution]
public sealed class GenreLookupJob(IGenreLookupRunner runner) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        context.Result = await runner.RunAsync(cancellationToken);
    }
}
