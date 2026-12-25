using System.Net;
using System.Net.Sockets;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WaveMP.Core.Images.Extensions;

namespace WaveMP.Core.Images.Tests.Downloads;

/// <summary>
/// The connections of the downloads of pictures from addresses: the server never connects to itself or to the
/// link-local network (e.g. the metadata service of cloud servers), whatever the address names or a redirect leads to;
/// the local network stays allowed.
/// </summary>
[TestFixture]
public class ImageDownloadTargetsTests
{
    [TestCase("localhost")]
    [TestCase("127.0.0.1")]
    public async Task Handler_AddressOfTheServerItself_NeverConnects(string host)
    {
        // "localhost" may name either loopback address first, so both listen on the same port.
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using TcpListener? listenerV6 = TryListen(IPAddress.IPv6Loopback, port);
        await using ServiceProvider services = new ServiceCollection().AddWaveMpLibraryImages().BuildServiceProvider();
        HttpMessageHandler handler = services.GetRequiredKeyedService<HttpMessageHandler>(
            ServiceCollectionExtensions.ImageDownloadHandlerKey);
        using HttpClient client = new(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(2) };

        Func<Task> request = () => client.GetAsync(new Uri($"http://{host}:{port}/cover.png"));

        await request.Should().ThrowAsync<Exception>();
        listener.Pending().Should().BeFalse("the handler must not even open a connection to {0}", host);
        (listenerV6?.Pending() ?? false).Should().BeFalse("the handler must not even open a connection to {0}", host);
    }

    private static TcpListener? TryListen(IPAddress address, int port)
    {
        TcpListener listener = new(address, port);
        try
        {
            listener.Start();
            return listener;
        }
        catch (SocketException)
        {
            // No IPv6 on this machine: then nothing connects there either.
            listener.Dispose();
            return null;
        }
    }
}
