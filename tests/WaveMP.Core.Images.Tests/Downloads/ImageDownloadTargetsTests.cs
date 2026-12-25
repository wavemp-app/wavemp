using System.Net;
using System.Net.Sockets;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WaveMP.Core.Images.Downloads;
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

    [TestCase("127.0.0.1")]
    [TestCase("0.0.0.0")]
    [TestCase("169.254.169.254")]
    [TestCase("224.0.0.1")]
    [TestCase("255.255.255.255")]
    [TestCase("::1")]
    [TestCase("::")]
    [TestCase("fe80::1")]
    [TestCase("ff02::1")]
    [TestCase("fd00:ec2::254")]
    [TestCase("::ffff:127.0.0.1")]
    // IPv6 addresses that carry an IPv4 address: NAT64, IPv4-compatible and 6to4.
    [TestCase("64:ff9b::7f00:1")]
    [TestCase("64:ff9b::a9fe:a9fe")]
    [TestCase("::127.0.0.1")]
    [TestCase("::a9fe:a9fe")]
    [TestCase("2002:7f00:1::1")]
    [TestCase("2002:a9fe:a9fe::1")]
    public void IsAllowed_AddressOfTheServerOrWithoutPictures_IsRefused(string address)
    {
        ImageDownloadTargets.IsAllowed(IPAddress.Parse(address)).Should().BeFalse();
    }

    [TestCase("8.8.8.8")]
    [TestCase("192.168.1.10")]
    [TestCase("10.0.0.5")]
    [TestCase("::ffff:192.168.1.10")]
    [TestCase("2001:db8::1")]
    [TestCase("fd12:3456::1")]
    [TestCase("64:ff9b::808:808")]
    [TestCase("2002:808:808::1")]
    public void IsAllowed_AddressOnTheInternetOrInTheLocalNetwork_IsAllowed(string address)
    {
        ImageDownloadTargets.IsAllowed(IPAddress.Parse(address)).Should().BeTrue();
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
