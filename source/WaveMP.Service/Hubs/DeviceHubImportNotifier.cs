using Microsoft.AspNetCore.SignalR;
using WaveMP.Core.Imports.Notifications;
using WaveMP.Data.Entities;
using WaveMP.Service.Mappings;

namespace WaveMP.Service.Hubs;

/// <summary>
/// Sends the changes of imports over the real-time connection (asyncapi.yaml, ImportChanged) to the open connections
/// of the profile that imported the file. Imports without a profile, such as the files of the import folder, go to the
/// open connections of the admins, the only profiles that see them.
/// </summary>
public sealed class DeviceHubImportNotifier(
    IHubContext<DeviceHub, IDeviceHubClient> hub,
    DeviceHubConnections connections) : IImportNotifier
{
    public Task ImportChangedAsync(ImportItem item, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> connectionIds = item.UserId is { } userId
            ? connections.ConnectionsOf(userId)
            : connections.AdminConnections();
        return connectionIds.Count == 0
            ? Task.CompletedTask
            : hub.Clients.Clients(connectionIds).ImportChanged(item.ToDto());
    }
}
