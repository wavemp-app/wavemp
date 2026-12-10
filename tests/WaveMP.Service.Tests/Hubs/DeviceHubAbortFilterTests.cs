using System.Reflection;
using AwesomeAssertions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Service.Hubs;

namespace WaveMP.Service.Tests.Hubs;

[TestFixture]
public class DeviceHubAbortFilterTests
{
    private static readonly MethodInfo _hubMethod = typeof(DeviceHub).GetMethod(nameof(DeviceHub.RegisterAsync))!;

    private readonly DeviceHubAbortFilter _filter = new(NullLogger<DeviceHubAbortFilter>.Instance);

    [Test]
    public async Task InvokeMethodAsync_WithoutCancellation_ReturnsTheResultOfTheCall()
    {
        object result = new();

        object? returned = await _filter.InvokeMethodAsync(
            CreateContext(CancellationToken.None),
            _ => ValueTask.FromResult<object?>(result));

        returned.Should().BeSameAs(result);
    }

    [Test]
    public async Task InvokeMethodAsync_CanceledBecauseTheConnectionClosed_EndsWithoutAnException()
    {
        using CancellationTokenSource aborted = new();
        await aborted.CancelAsync();

        object? returned = await _filter.InvokeMethodAsync(
            CreateContext(aborted.Token),
            _ => throw new TaskCanceledException());

        returned.Should().BeNull();
    }

    [Test]
    public async Task InvokeMethodAsync_CanceledWhileTheConnectionIsOpen_Throws()
    {
        Func<Task> invoke = async () => await _filter.InvokeMethodAsync(
            CreateContext(CancellationToken.None),
            _ => throw new OperationCanceledException());

        await invoke.Should().ThrowAsync<OperationCanceledException>();
    }

    [Test]
    public async Task InvokeMethodAsync_WithOtherErrorAfterTheConnectionClosed_Throws()
    {
        using CancellationTokenSource aborted = new();
        await aborted.CancelAsync();

        Func<Task> invoke = async () => await _filter.InvokeMethodAsync(
            CreateContext(aborted.Token),
            _ => throw new HubException(DeviceHubDefaults.SessionEndedError));

        await invoke.Should().ThrowAsync<HubException>();
    }

    private static HubInvocationContext CreateContext(CancellationToken connectionAborted)
    {
        HubCallerContext caller = Substitute.For<HubCallerContext>();
        caller.ConnectionAborted.Returns(connectionAborted);
        caller.ConnectionId.Returns("connection");
        return new HubInvocationContext(
            caller,
            Substitute.For<IServiceProvider>(),
            Substitute.For<Hub>(),
            _hubMethod,
            []);
    }
}
