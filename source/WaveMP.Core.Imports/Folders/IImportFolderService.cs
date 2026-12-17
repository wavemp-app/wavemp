namespace WaveMP.Core.Imports.Folders;

/// <summary>
/// The state of the watched import folder for the admin, and a look into it on request.
/// </summary>
public interface IImportFolderService
{
    /// <summary>
    /// The state of the import folder: switched off, missing, read-only or watched, with the number of its files that
    /// wait or are in <c>_failed</c>.
    /// </summary>
    Task<ImportFolderStatus> GetStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Has the watcher look into the import folder at once instead of after the polling interval.
    /// </summary>
    void RequestCheck();
}
