using System.Diagnostics;
using WaveMP.Testing.Databases;

namespace WaveMP.Service.Tests.IntegrationTests.Waits;

/// <summary>
/// Every wait of the integration tests for work the service does in the background: scans and the jobs they start,
/// runs of jobs, organize operations and the queue of the scrobbles. It reads the state every 100 ms until it is
/// done, with one limit for all of them, and fails with the last state it saw, so a failure tells what was still
/// going on instead of ending in a <see cref="TaskCanceledException"/>.
/// </summary>
internal static class BackgroundWait
{
    /// <summary>
    /// How long a wait may take: as long as the tests allow one command of their own
    /// (<see cref="TestDatabaseSettings.CommandTimeoutSeconds"/>). The work in the background runs queries against the
    /// same PostgreSQL instance and ffmpeg on the same processors as all test projects that run in parallel, so on a
    /// busy machine it slows down as much as the tests themselves; a job of a few seconds took more than the 60 s
    /// this wait allowed before. The limit only matters when the work does not end, which still fails the test.
    /// </summary>
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(TestDatabaseSettings.CommandTimeoutSeconds);

    private static readonly TimeSpan _interval = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Reads the state until it is done and returns it.
    /// </summary>
    /// <param name="read">Reads the state, e.g. through the API.</param>
    /// <param name="isDone">Whether the work is done.</param>
    /// <param name="describe">What is still going on, for the message of a failure.</param>
    public static async Task<T> UntilAsync<T>(Func<Task<T>> read, Func<T, bool> isDone, Func<T, string> describe)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            T state = await read();
            if (isDone(state))
            {
                return state;
            }

            if (watch.Elapsed >= Limit)
            {
                Assert.Fail($"Not done after {Limit.TotalSeconds} s: {describe(state)}");
            }

            await Task.Delay(_interval);
        }
    }

    /// <summary>
    /// Waits until the condition holds.
    /// </summary>
    /// <param name="condition">Reads whether the work is done.</param>
    /// <param name="description">What the test waits for, for the message of a failure.</param>
    public static Task UntilAsync(Func<Task<bool>> condition, string description)
    {
        return UntilAsync(condition, done => done, _ => description);
    }
}
