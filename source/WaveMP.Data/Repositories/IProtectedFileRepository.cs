using WaveMP.Data.Projections;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Reads the copy-protected files of the library. Nothing is tracked.
/// </summary>
public interface IProtectedFileRepository
{
    /// <summary>
    /// Lists the copy-protected audio and video files, sorted by media source and path.
    /// </summary>
    Task<Page<ProtectedFileRow>> ListAsync(int offset, int limit, CancellationToken cancellationToken = default);
}
