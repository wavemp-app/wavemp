using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Organizing.Options;

namespace WaveMP.Core.Organizing.Automatic;

/// <summary>
/// Works off the queue of automatic organizing in the background: shortly after the start (songs left from the last
/// run), whenever a song was queued or the setting was switched on, when the next song is due, while songs wait for
/// another try, and otherwise after the idle interval. The queue lives in the database, so nothing is lost on a
/// restart; this is no Quartz job, so the run history of the jobs is not filled with a run per change.
/// </summary>
internal sealed class AutoOrganizeWorker(
    IServiceScopeFactory scopeFactory,
    AutoOrganizeSignal signal,
    TimeProvider timeProvider,
    IOptions<OrganizeOptions> options,
    ILogger<AutoOrganizeWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        OrganizeOptions settings = options.Value;
        TimeSpan idle = settings.AutomaticIdleInterval > TimeSpan.Zero
            ? settings.AutomaticIdleInterval
            : TimeSpan.FromMinutes(1);
        TimeSpan retry = settings.AutomaticRetryInterval > TimeSpan.Zero
            ? settings.AutomaticRetryInterval
            : TimeSpan.FromSeconds(1);
        try
        {
            if (settings.AutomaticStartupDelay > TimeSpan.Zero)
            {
                await Task.Delay(settings.AutomaticStartupDelay, timeProvider, stoppingToken);
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                TimeSpan wait;
                try
                {
                    await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
                    AutoOrganizeRound round = await scope.ServiceProvider
                        .GetRequiredService<AutoOrganizeProcessor>()
                        .ProcessAsync(stoppingToken);
                    wait = round.NextRunAt is { } next ? next - timeProvider.GetUtcNow() : idle;
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(exception, "Automatic organizing failed");
                    wait = retry;
                }

                if (wait <= TimeSpan.Zero)
                {
                    continue;
                }

                await signal.WaitAsync(wait < idle ? wait : idle, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }
}
