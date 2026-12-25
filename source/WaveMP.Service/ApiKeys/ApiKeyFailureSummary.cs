namespace WaveMP.Service.ApiKeys;

/// <summary>
/// Writes the summary of the wrong API keys (see <see cref="ApiKeyFailureLimiter.WriteSummary"/>) once per
/// <see cref="ApiKeyFailureLimiter.Window"/>.
/// </summary>
public sealed class ApiKeyFailureSummary(ApiKeyFailureLimiter limiter, TimeProvider timeProvider) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(ApiKeyFailureLimiter.Window, timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                limiter.WriteSummary();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The server stops.
        }
    }
}
