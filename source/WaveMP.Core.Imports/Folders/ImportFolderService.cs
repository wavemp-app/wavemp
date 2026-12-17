using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Imports.Folders;

internal sealed class ImportFolderService(
    ImportFolder folder,
    ImportFolderWatcher watcher,
    ISettingsSnapshot<ImportFolderSettings> settings,
    IImportItemRepository repository) : IImportFolderService
{
    private static readonly ImportStatus[] _waiting = [ImportStatus.Queued, ImportStatus.Processing];

    public async Task<ImportFolderStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        ImportFolderState state = settings.Current.Enabled ? folder.Probe() : ImportFolderState.Disabled;
        bool watching = state == ImportFolderState.Watching;
        ImportFolderWatch watch = watcher.Status;
        int waiting = await repository.CountAsync(ImportOrigin.Folder, _waiting, cancellationToken);
        return new ImportFolderStatus(
            folder.RootPath,
            state,
            watching && watch.FileEvents,
            waiting,
            state == ImportFolderState.Missing ? 0 : folder.CountFailed(),
            watch.LastCheckedAt);
    }

    public void RequestCheck()
    {
        watcher.RequestCheck();
    }
}
