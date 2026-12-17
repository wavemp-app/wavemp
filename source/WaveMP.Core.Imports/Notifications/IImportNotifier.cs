using WaveMP.Data.Entities;

namespace WaveMP.Core.Imports.Notifications;

/// <summary>
/// Tells the clients that an import changed its status or step, e.g. over the real-time connection of the devices.
/// Failures to tell are logged and never stop the import.
/// </summary>
public interface IImportNotifier
{
    Task ImportChangedAsync(ImportItem item, CancellationToken cancellationToken = default);
}
