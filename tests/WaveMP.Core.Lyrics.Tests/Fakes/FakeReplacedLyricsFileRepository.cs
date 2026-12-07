using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Lyrics.Tests.Fakes;

/// <summary>
/// The replaced lyrics files in memory, as the repository returns them.
/// </summary>
internal sealed class FakeReplacedLyricsFileRepository : IReplacedLyricsFileRepository
{
    public List<ReplacedLyricsFile> Files { get; } = [];

    /// <summary>
    /// Set to make the next additions fail, as when the database is gone.
    /// </summary>
    public bool Fails { get; set; }

    public Task AddAsync(ReplacedLyricsFile file, CancellationToken cancellationToken = default)
    {
        if (Fails)
        {
            throw new InvalidOperationException("The database is gone.");
        }

        Files.Add(file);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ReplacedLyricsFile>> ListInFolderAsync(
        Guid sourceId,
        string directoryPath,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<ReplacedLyricsFile>>([.. Files
            .Where(file => file.SourceId == sourceId && file.DirectoryPath == directoryPath)
            .OrderByDescending(file => file.ReplacedAt)
            .ThenByDescending(file => file.Id)]);
    }

    public Task<ReplacedLyricsFile?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Files.FirstOrDefault(file => file.Id == id));
    }
}
