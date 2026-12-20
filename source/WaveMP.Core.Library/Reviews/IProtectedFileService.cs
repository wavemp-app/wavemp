using WaveMP.Data.Projections;
using WaveMP.Data.Queries;

namespace WaveMP.Core.Library.Reviews;

/// <summary>
/// The copy-protected files of the library for the review area of the admins: audio and video files whose sound or
/// picture is protected by a copy protection (DRM), found by the scan. No song plays them; WaveMP never removes or
/// gets around the protection.
/// </summary>
public interface IProtectedFileService
{
    /// <summary>
    /// Lists the copy-protected files, sorted by media source and path.
    /// </summary>
    Task<Page<ProtectedFileRow>> ListAsync(int offset, int limit, CancellationToken cancellationToken = default);
}
