using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.CdRips.Options;
using WaveMP.Core.CdRips.Processing;

namespace WaveMP.Core.CdRips.Queues;

/// <summary>
/// Works off the queue of the ripped CDs in the background, one disc at a time: shortly after the start (the rips left
/// from the last run, an interrupted one first), whenever all tracks of a rip are there and otherwise after the idle
/// interval. While the tracks of a rip are in the import pipeline, it looks every few seconds whether their imports
/// ended. The queue lives in the database, so nothing is lost on a restart; this is no Quartz job, so the run history
/// of the jobs is not filled with a run per disc.
/// </summary>
internal sealed class CdRipWorker(
    IServiceScopeFactory scopeFactory,
    CdRipSignal signal,
    TimeProvider timeProvider,
    IOptions<CdRipOptions> options,
    ILogger<CdRipWorker> logger) : BackgroundService
{
    /// <summary>
    /// Shortest wait between two rounds, so a queue that cannot be worked off never keeps the processor busy.
    /// </summary>
    private static readonly TimeSpan _minWait = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        CdRipOptions settings = options.Value;
        TimeSpan idle = settings.IdleInterval > _minWait ? settings.IdleInterval : _minWait;
        TimeSpan check = settings.ImportCheckInterval > _minWait ? settings.ImportCheckInterval : _minWait;
        try
        {
            if (settings.StartupDelay > TimeSpan.Zero)
            {
                await Task.Delay(settings.StartupDelay, timeProvider, stoppingToken);
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                bool importing = false;
                try
                {
                    importing = await RunRoundAsync(stoppingToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(exception, "The processing of the ripped CDs failed");
                }

                await signal.WaitAsync(importing ? check : idle, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }

    /// <summary>
    /// One round; returns whether rips wait for their imports.
    /// </summary>
    private async Task<bool> RunRoundAsync(CancellationToken stoppingToken)
    {
        await using (AsyncServiceScope scope = scopeFactory.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ICdRipProcessor>().CleanUpAsync(stoppingToken);
        }

        bool processed;
        do
        {
            // A scope of its own for every disc, so the database context does not grow with the queue.
            await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
            processed = await scope.ServiceProvider.GetRequiredService<ICdRipProcessor>()
                .ProcessNextAsync(stoppingToken);
        }
        while (processed && !stoppingToken.IsCancellationRequested);

        await using (AsyncServiceScope scope = scopeFactory.CreateAsyncScope())
        {
            return await scope.ServiceProvider.GetRequiredService<ICdRipProcessor>()
                .FinishImportedAsync(stoppingToken);
        }
    }
}
