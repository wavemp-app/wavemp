using Microsoft.AspNetCore.SignalR;
using WaveMP.Core.Imports.Notifications;
using WaveMP.Data.Entities;
using WaveMP.Service.Mappings;

namespace WaveMP.Service.Hubs;

/// <summary>
/// Sends the changes of imports over the real-time connection (asyncapi.yaml, ImportChanged) to the open connections
/// of the profile that imported the file. Imports without a profile are told to nobody.
/// </summary>
public sealed class DeviceHubImportNotifier(
    IHubContext<DeviceHub, IDeviceHubClient> hub,
    DeviceHubConnections connections) : IImportNotifier
{
    public Task ImportChangedAsync(ImportItem item, CancellationToken cancellationToken = default)
    {
        if (item.UserId is not { } userId || connections.ConnectionsOf(userId) is not { Count: > 0 } connectionIds)
        {
            return Task.CompletedTask;
        }

        return hub.Clients.Clients(connectionIds).ImportChanged(item.ToDto());
    }
}
