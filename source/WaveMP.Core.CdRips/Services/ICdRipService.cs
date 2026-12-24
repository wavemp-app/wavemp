using WaveMP.Data.Entities;
using WaveMP.Data.Queries;

namespace WaveMP.Core.CdRips.Services;

/// <summary>
/// Ripped audio CDs: a desktop app starts a rip with the table of contents and the CD-Text of the disc and uploads
/// the WAV file of each track; once all are there, the server looks the disc up, encodes the tracks to FLAC with their
/// tags and hands them to the import pipeline (see <see cref="Data.Entities.CdRip"/>).
/// </summary>
public interface ICdRipService
{
    Task<CdRipCreateResult> CreateAsync(
        Guid userId,
        CreateCdRipCommand command,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes the WAV file of a track as a whole; an upload of a track that is there already replaces it.
    /// </summary>
    Task<CdRipUploadResult> UploadTrackAsync(
        Guid id,
        CdRipViewer viewer,
        int number,
        Stream content,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// A rip the profile may see, or <c>null</c>.
    /// </summary>
    Task<CdRip?> GetAsync(Guid id, CdRipViewer viewer, CancellationToken cancellationToken = default);

    /// <summary>
    /// One page of the rips the profile may see (only its own with <paramref name="onlyOwn"/>), the newest first.
    /// </summary>
    Task<Page<CdRip>> ListAsync(
        CdRipViewer viewer,
        int offset,
        int limit,
        bool onlyOwn,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a rip with its WAV files; imports of its tracks stay.
    /// </summary>
    Task<CdRipRemoveStatus> RemoveAsync(Guid id, CdRipViewer viewer, CancellationToken cancellationToken = default);
}
