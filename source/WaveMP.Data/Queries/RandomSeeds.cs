namespace WaveMP.Data.Queries;

/// <summary>
/// The seeds of the weighted random selections of songs (<see cref="RandomSelection.Weighted"/>): every selection
/// draws with a seed of its own, which decides its order together with the ids of the songs. The service takes them
/// from <see cref="Random.Shared"/>, so every selection is as random as a draw of the database; a test passes a
/// generator with a fixed seed, so its draws are the same in every run, whatever plan or connection the database uses.
/// </summary>
/// <param name="random">The generator of the seeds. One instance may be shared by parallel requests.</param>
public sealed class RandomSeeds(Random random)
{
    private readonly Lock _lock = new();

    /// <summary>
    /// The seeds of the service.
    /// </summary>
    public static RandomSeeds Shared { get; } = new(Random.Shared);

    /// <summary>
    /// The seed of the next selection.
    /// </summary>
    public long Next()
    {
        // A generator with a fixed seed is not thread-safe, unlike Random.Shared.
        lock (_lock)
        {
            return random.NextInt64(long.MinValue, long.MaxValue);
        }
    }
}
