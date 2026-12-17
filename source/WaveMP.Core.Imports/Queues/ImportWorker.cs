using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Imports.Options;

namespace WaveMP.Core.Imports.Queues;

/// <summary>
/// Works off the queue of the import pipeline in the background, one file at a time: shortly after the start (the
/// imports left from the last run, an interrupted one first), whenever a file is complete and otherwise after the idle
/// interval. The queue lives in the database, so nothing is lost on a restart; this is no Quartz job, so the run
/// history of the jobs is not filled with a run per file.
/// </summary>
internal sealed class ImportWorker(
    IServiceScopeFactory scopeFactory,
    ImportSignal signal,
    TimeProvider timeProvider,
    IOptions<ImportOptions> options,
    ILogger<ImportWorker> logger) : BackgroundService
{
    /// <summary>
    /// Shortest wait between two rounds, so a queue that cannot be worked off never keeps the processor busy.
    /// </summary>
    private static readonly TimeSpan _minWait = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        ImportOptions settings = options.Value;
        TimeSpan idle = settings.IdleInterval > _minWait ? settings.IdleInterval : _minWait;
        try
        {
            if (settings.StartupDelay > TimeSpan.Zero)
            {
                await Task.Delay(settings.StartupDelay, timeProvider, stoppingToken);
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await RunRoundAsync(stoppingToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(exception, "The import pipeline failed");
                }

                await signal.WaitAsync(idle, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }

    private async Task RunRoundAsync(CancellationToken stoppingToken)
    {
        await using (AsyncServiceScope scope = scopeFactory.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IImportQueueProcessor>().CleanUpAsync(stoppingToken);
        }

        bool processed;
        do
        {
            // A scope of its own for every file, so the database context does not grow with the queue.
            await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
            processed = await scope.ServiceProvider
                .GetRequiredService<IImportQueueProcessor>()
                .ProcessNextAsync(stoppingToken);
        }
        while (processed && !stoppingToken.IsCancellationRequested);
    }
}
