using Microsoft.AspNetCore.SignalR;

namespace WaveMP.Service.Hubs;

/// <summary>
/// Ends a call quietly when its connection closes while the call runs (the page was closed or reloaded, the network
/// dropped, or the session ended and its connection was closed). The work of the call stops through
/// <see cref="HubCallerContext.ConnectionAborted"/>; without this filter, the cancellation would reach SignalR, which
/// logs every exception of a call as an error, although nothing went wrong on the side of the server. Nobody receives
/// the result of such a call, so it ends without one. The first filter of the hub, so it also covers the check of the
/// session (<see cref="DeviceHubSessionFilter"/>).
/// </summary>
public sealed class DeviceHubAbortFilter(ILogger<DeviceHubAbortFilter> logger) : IHubFilter
{
    public async ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        HubCallerContext context = invocationContext.Context;
        try
        {
            return await next(invocationContext);
        }
        catch (OperationCanceledException) when (context.ConnectionAborted.IsCancellationRequested)
        {
            logger.LogDebug(
                "The call {HubMethod} of connection {ConnectionId} ended because the connection closed",
                invocationContext.HubMethodName,
                context.ConnectionId);
            return null;
        }
    }
}
