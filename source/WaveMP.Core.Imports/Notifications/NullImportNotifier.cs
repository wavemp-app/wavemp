using WaveMP.Data.Entities;

namespace WaveMP.Core.Imports.Notifications;

/// <summary>
/// Tells nobody; the default until the host registers a notifier of its own.
/// </summary>
internal sealed class NullImportNotifier : IImportNotifier
{
    public Task ImportChangedAsync(ImportItem item, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
