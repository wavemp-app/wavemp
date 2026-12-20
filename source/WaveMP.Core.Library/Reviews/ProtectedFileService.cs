using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Library.Reviews;

internal sealed class ProtectedFileService(IProtectedFileRepository files) : IProtectedFileService
{
    public Task<Page<ProtectedFileRow>> ListAsync(
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return files.ListAsync(offset, limit, cancellationToken);
    }
}
