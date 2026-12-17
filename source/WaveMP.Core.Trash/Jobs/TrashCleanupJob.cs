using Quartz;
using WaveMP.Core.Trash.Services;

namespace WaveMP.Core.Trash.Jobs;

/// <summary>
/// Cleans up the trash of the media folders as background job, periodically and when an admin starts it: deletes the
/// files whose time in the trash ran out, records files without entry and drops entries without file. Never runs in
/// parallel to itself; the numbers become part of the run history.
/// </summary>
[DisallowConcurrentExecution]
public sealed class TrashCleanupJob(ITrashService trash) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        context.Result = await trash.CleanUpAsync(cancellationToken);
    }
}
