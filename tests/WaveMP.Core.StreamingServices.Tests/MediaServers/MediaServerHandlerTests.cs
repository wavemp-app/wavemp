using System.Net;
using System.Net.Sockets;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WaveMP.Core.StreamingServices.Extensions;

namespace WaveMP.Core.StreamingServices.Tests.MediaServers;

/// <summary>
/// The HTTP handler of the media servers as the host registers it, against listeners on the loopback addresses of the
/// test machine: no address of the server itself is ever connected to, however it is written, and no proxy of the
/// system is used.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MediaServerHandlerTests
{
    // Loopback written in the forms an address may take: as a name, decimal, octal, hexadecimal, shortened, with a
    // trailing dot and as IPv4-mapped or IPv4-compatible IPv6 address.
    [TestCase("localhost")]
    [TestCase("127.0.0.1")]
    [TestCase("127.1")]
    [TestCase("2130706433")]
    [TestCase("0x7f000001")]
    [TestCase("0x7f.0.0.1")]
    [TestCase("0177.0.0.1")]
    [TestCase("127.0.0.1.")]
    [TestCase("localhost.")]
    [TestCase("[::ffff:127.0.0.1]")]
    [TestCase("[::1]")]
    public async Task Handler_AddressOfTheServerItself_NeverConnects(string host)
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using TcpListener? listenerV6 = TryListen(IPAddress.IPv6Loopback, port);
        await using ServiceProvider services = new ServiceCollection()
            .AddWaveMpStreamingServices()
            .BuildServiceProvider();
        using HttpClient client = new(Handler(services), disposeHandler: false) { Timeout = TimeSpan.FromSeconds(2) };

        Func<Task> request = () => client.GetAsync(new Uri($"http://{host}:{port}/identity"));

        await request.Should().ThrowAsync<HttpRequestException>();
        listener.Pending().Should().BeFalse("the handler must not even open a connection to {0}", host);
        (listenerV6?.Pending() ?? false).Should().BeFalse("the handler must not even open a connection to {0}", host);
    }

    [Test]
    public async Task Handler_ProxyOfTheSystem_IsNotUsed()
    {
        using TcpListener proxy = new(IPAddress.Loopback, 0);
        proxy.Start();
        IWebProxy before = HttpClient.DefaultProxy;
        HttpClient.DefaultProxy = new WebProxy($"http://127.0.0.1:{((IPEndPoint)proxy.LocalEndpoint).Port}");
        try
        {
            await using ServiceProvider services = new ServiceCollection()
                .AddWaveMpStreamingServices()
                .BuildServiceProvider();
            using HttpClient client = new(Handler(services), disposeHandler: false)
            {
                Timeout = TimeSpan.FromSeconds(2),
            };

            // The top-level domain "invalid" never resolves (RFC 2606); a proxy would take the request anyway.
            Func<Task> request = () => client.GetAsync(new Uri("http://media.invalid:32400/identity"));

            await request.Should().ThrowAsync<HttpRequestException>();
            proxy.Pending().Should().BeFalse("the request must not go to the proxy of the system");
        }
        finally
        {
            HttpClient.DefaultProxy = before;
        }
    }

    private static HttpMessageHandler Handler(ServiceProvider services)
    {
        return services.GetRequiredKeyedService<HttpMessageHandler>(ServiceCollectionExtensions.MediaServersHandlerKey);
    }

    private static TcpListener? TryListen(IPAddress address, int port)
    {
        try
        {
            TcpListener listener = new(address, port);
            listener.Start();
            return listener;
        }
        catch (SocketException)
        {
            return null;
        }
    }
}
