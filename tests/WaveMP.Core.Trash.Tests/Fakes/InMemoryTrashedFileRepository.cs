using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Trash.Tests.Fakes;

/// <summary>
/// The entries of the trash in memory, sorted like the real repository.
/// </summary>
internal sealed class InMemoryTrashedFileRepository : ITrashedFileRepository
{
    public List<TrashedFile> Files { get; } = [];

    /// <summary>
    /// Makes adding fail, like a database that cannot be reached.
    /// </summary>
    public bool FailToAdd { get; set; }

    public Task AddAsync(IReadOnlyList<TrashedFile> files, CancellationToken cancellationToken = default)
    {
        if (FailToAdd && files.Count > 0)
        {
            throw new InvalidOperationException("The database is gone.");
        }

        Files.AddRange(files);
        return Task.CompletedTask;
    }

    public Task<TrashedFile?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Files.FirstOrDefault(file => file.Id == id));
    }

    public Task<Page<TrashedFile>> ListAsync(
        TrashedFileListQuery query,
        CancellationToken cancellationToken = default)
    {
        IOrderedEnumerable<TrashedFile> sorted = (query.Sort, query.Direction) switch
        {
            (TrashedFileSortField.Path, SortDirection.Asc) => Files.OrderBy(file => file.OriginalPath),
            (TrashedFileSortField.Path, _) => Files.OrderByDescending(file => file.OriginalPath),
            (TrashedFileSortField.Size, SortDirection.Asc) => Files.OrderBy(file => file.Size),
            (TrashedFileSortField.Size, _) => Files.OrderByDescending(file => file.Size),
            (_, SortDirection.Asc) => Files.OrderBy(file => file.TrashedAt),
            _ => Files.OrderByDescending(file => file.TrashedAt),
        };
        List<TrashedFile> items = [.. sorted.ThenBy(file => file.Id).Skip(query.Offset).Take(query.Limit)];
        return Task.FromResult(new Page<TrashedFile>(items, query.Offset, query.Limit, Files.Count));
    }

    public Task<IReadOnlyList<TrashedFile>> ListAllAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<TrashedFile>>([.. Files.OrderBy(file => file.TrashedAt)]);
    }

    public Task<TrashedFileSummary> SummarizeAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new TrashedFileSummary(Files.Count, Files.Sum(file => file.Size)));
    }

    public Task<int> RemoveAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Files.RemoveAll(file => ids.Contains(file.Id)));
    }
}
