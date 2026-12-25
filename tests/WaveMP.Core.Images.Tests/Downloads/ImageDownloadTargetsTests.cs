using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WaveMP.Core.Images.Downloads;
using WaveMP.Core.Images.Extensions;
using WaveMP.Core.Images.Options;

namespace WaveMP.Core.Images.Tests.Downloads;

/// <summary>
/// The connections of the downloads of pictures from addresses: the server never connects to itself or to the
/// link-local network (e.g. the metadata service of cloud servers), whatever the address names or a redirect leads to,
/// also not through a proxy; the local network only if the admin allows it. Names that are refused, unknown or slow
/// fail after the same time, so the time does not tell which names exist in the network of the server.
/// </summary>
[TestFixture]
public class ImageDownloadTargetsTests
{
    private static readonly TimeSpan _resolutionTime = TimeSpan.FromSeconds(1);

    /// <summary>
    /// How much earlier than planned a timer of the system may fire.
    /// </summary>
    private static readonly TimeSpan _timerTolerance = TimeSpan.FromMilliseconds(50);

    /// <summary>
    /// The longest a failed lookup may take beyond <see cref="_resolutionTime"/>, also on a busy machine.
    /// </summary>
    private static readonly TimeSpan _lateTolerance = TimeSpan.FromSeconds(4);

    /// <summary>
    /// A host name that no resolver knows: the top-level domain <c>invalid</c> is reserved for that (RFC 2606).
    /// </summary>
    private const string UnknownHost = "wavemp-unknown-host.invalid";

    [TestCase("localhost")]
    [TestCase("127.0.0.1")]
    public async Task Handler_AddressOfTheServerItself_NeverConnects(string host)
    {
        // "localhost" may name either loopback address first, so both listen on the same port.
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using TcpListener? listenerV6 = TryListen(IPAddress.IPv6Loopback, port);
        await using ServiceProvider services = new ServiceCollection()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddWaveMpLibraryImages()
            .BuildServiceProvider();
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
    [TestCase("1.1.1.1")]
    [TestCase("172.32.0.1")]
    [TestCase("100.128.0.1")]
    [TestCase("2001:db8::1")]
    [TestCase("64:ff9b::808:808")]
    [TestCase("2002:808:808::1")]
    public void IsAllowed_AddressOnTheInternet_IsAllowed(string address)
    {
        ImageDownloadTargets.IsAllowed(IPAddress.Parse(address)).Should().BeTrue();
    }

    // The private ranges (also of the Docker network of WaveMP and its database), the shared addresses of carriers
    // and VPNs, the benchmark range and the local IPv6 ranges, also when an IPv6 address carries such an address.
    [TestCase("10.0.0.5")]
    [TestCase("172.16.0.1")]
    [TestCase("172.31.255.254")]
    [TestCase("192.168.1.10")]
    [TestCase("100.64.0.1")]
    [TestCase("198.18.0.1")]
    [TestCase("fd12:3456::1")]
    [TestCase("fc00::1")]
    [TestCase("fec0::1")]
    [TestCase("::ffff:192.168.1.10")]
    [TestCase("64:ff9b::a00:5")]
    [TestCase("2002:c0a8:10a::1")]
    public void IsAllowed_AddressInTheLocalNetwork_IsRefusedByDefault(string address)
    {
        ImageDownloadTargets.IsAllowed(IPAddress.Parse(address)).Should().BeFalse();
    }

    [TestCase("10.0.0.5")]
    [TestCase("172.16.0.1")]
    [TestCase("192.168.1.10")]
    [TestCase("100.64.0.1")]
    [TestCase("fd12:3456::1")]
    [TestCase("::ffff:192.168.1.10")]
    public void IsAllowed_AddressInTheLocalNetworkWhenAllowed_IsAllowed(string address)
    {
        ImageDownloadTargets.IsAllowed(IPAddress.Parse(address), allowLocalNetwork: true).Should().BeTrue();
    }

    [TestCase("127.0.0.1")]
    [TestCase("::1")]
    [TestCase("169.254.169.254")]
    [TestCase("fd00:ec2::254")]
    [TestCase("fe80::1")]
    [TestCase("0.0.0.0")]
    public void IsAllowed_AddressOfTheServerOrLinkLocalWhenTheLocalNetworkIsAllowed_IsRefused(string address)
    {
        ImageDownloadTargets.IsAllowed(IPAddress.Parse(address), allowLocalNetwork: true).Should().BeFalse();
    }

    [TestCase("localhost")]
    [TestCase("127.0.0.1")]
    [TestCase("10.0.0.5")]
    [TestCase("192.168.1.10")]
    [TestCase("169.254.169.254")]
    public async Task HandlerThroughAProxy_TargetOfTheServerOrTheLocalNetwork_NeverReachesTheProxy(string host)
    {
        await using var proxy = FakeProxy.Start();
        using HttpMessageHandler handler = ImageDownloadTargets.CreateHandler(
            new ImageDownloadOptions(),
            new WebProxy(proxy.Address));
        using HttpClient client = new(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(5) };

        Func<Task> request = () => client.GetAsync(new Uri($"http://{host}:8080/cover.png"));

        await request.Should().ThrowAsync<HttpRequestException>();
        proxy.Requests.Should().BeEmpty("the proxy would connect to {0} for the server", host);
    }

    [TestCase("http://93.184.215.14/cover.png", false)]
    [TestCase("http://192.168.1.10/cover.png", true)]
    public async Task HandlerThroughAProxy_AllowedTarget_GoesThroughTheProxy(string address, bool allowLocalNetwork)
    {
        // The proxy itself listens on the server: the admin set it, so it may be anywhere.
        await using var proxy = FakeProxy.Start();
        using HttpMessageHandler handler = ImageDownloadTargets.CreateHandler(
            new ImageDownloadOptions { AllowLocalNetwork = allowLocalNetwork },
            new WebProxy(proxy.Address));
        using HttpClient client = new(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(5) };

        using HttpResponseMessage response = await client.GetAsync(new Uri(address));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        proxy.Requests.Should().Equal($"GET {address} HTTP/1.1");
    }

    [TestCase("localhost")]
    [TestCase(UnknownHost)]
    public async Task Handler_NameThatIsRefusedOrUnknown_FailsOnceTheResolutionTimeIsOver(string host)
    {
        using HttpMessageHandler handler = ImageDownloadTargets.CreateHandler(
            new ImageDownloadOptions { NameResolutionTime = _resolutionTime },
            proxy: null);
        using HttpClient client = new(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(30) };
        var stopwatch = Stopwatch.StartNew();

        Func<Task> request = () => client.GetAsync(new Uri($"http://{host}:8080/cover.png"));

        await request.Should().ThrowAsync<HttpRequestException>();
        stopwatch.Elapsed.Should().BeGreaterThanOrEqualTo(_resolutionTime - _timerTolerance)
            .And.BeLessThan(_resolutionTime + _lateTolerance);
    }

    [Test]
    public async Task HandlerThroughAProxy_UnknownName_FailsOnceTheResolutionTimeIsOverWithoutReachingTheProxy()
    {
        await using var proxy = FakeProxy.Start();
        using HttpMessageHandler handler = ImageDownloadTargets.CreateHandler(
            new ImageDownloadOptions { NameResolutionTime = _resolutionTime },
            new WebProxy(proxy.Address));
        using HttpClient client = new(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(30) };
        var stopwatch = Stopwatch.StartNew();

        Func<Task> request = () => client.GetAsync(new Uri($"http://{UnknownHost}/cover.png"));

        await request.Should().ThrowAsync<HttpRequestException>();
        stopwatch.Elapsed.Should().BeGreaterThanOrEqualTo(_resolutionTime - _timerTolerance)
            .And.BeLessThan(_resolutionTime + _lateTolerance);
        proxy.Requests.Should().BeEmpty();
    }

    [TestCase("10.0.0.5")]
    [TestCase("127.0.0.1")]
    public async Task ResolveAllowed_NameOfARefusedAddress_FailsOnceTheResolutionTimeIsOver(string address)
    {
        await ShouldFailOnceTheResolutionTimeIsOverAsync((_, _) => Task.FromResult(new[] { IPAddress.Parse(address) }));
    }

    [Test]
    public async Task ResolveAllowed_UnknownName_FailsOnceTheResolutionTimeIsOver()
    {
        await ShouldFailOnceTheResolutionTimeIsOverAsync((_, _) =>
            Task.FromException<IPAddress[]>(new SocketException((int)SocketError.HostNotFound)));
    }

    [Test]
    public async Task ResolveAllowed_LookupThatNeverEnds_FailsOnceTheResolutionTimeIsOver()
    {
        // Like a resolver that ignores the cancellation, e.g. one that waits for a server that does not answer.
        TaskCompletionSource<IPAddress[]> never = new();

        await ShouldFailOnceTheResolutionTimeIsOverAsync((_, _) => never.Task);
    }

    [Test]
    public async Task ResolveAllowed_NameOnTheInternet_GoesOnAtOnce()
    {
        IPAddress[] internet = [IPAddress.Parse("93.184.215.14")];
        var stopwatch = Stopwatch.StartNew();

        IPAddress[] addresses = await ImageDownloadTargets.ResolveAllowedAsync(
            "pictures.example",
            allowLocalNetwork: false,
            _resolutionTime,
            (_, _) => Task.FromResult(internet),
            CancellationToken.None);

        addresses.Should().Equal(internet);
        stopwatch.Elapsed.Should().BeLessThan(_resolutionTime / 2);
    }

    private static async Task ShouldFailOnceTheResolutionTimeIsOverAsync(
        Func<string, CancellationToken, Task<IPAddress[]>> resolve)
    {
        var stopwatch = Stopwatch.StartNew();

        Func<Task> lookup = () => ImageDownloadTargets.ResolveAllowedAsync(
            "pictures.example",
            allowLocalNetwork: false,
            _resolutionTime,
            resolve,
            CancellationToken.None);

        await lookup.Should().ThrowAsync<HttpRequestException>();
        stopwatch.Elapsed.Should().BeGreaterThanOrEqualTo(_resolutionTime - _timerTolerance)
            .And.BeLessThan(_resolutionTime + _lateTolerance);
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

    /// <summary>
    /// A proxy on the loopback address that answers every request with 200 and records its request line.
    /// </summary>
    private sealed class FakeProxy : IAsyncDisposable
    {
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _stop = new();
        private readonly List<string> _requests = [];
        private readonly Task _loop;

        private FakeProxy()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            _loop = AnswerAsync();
        }

        public Uri Address => new($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}");

        public IReadOnlyList<string> Requests
        {
            get
            {
                lock (_requests)
                {
                    return [.. _requests];
                }
            }
        }

        public static FakeProxy Start()
        {
            return new FakeProxy();
        }

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            _listener.Stop();
            try
            {
                await _loop;
            }
            catch (Exception exception) when (exception
                is OperationCanceledException or SocketException or ObjectDisposedException)
            {
                // Stopped while waiting for the next connection.
            }

            _listener.Dispose();
            _stop.Dispose();
        }

        private async Task AnswerAsync()
        {
            while (!_stop.IsCancellationRequested)
            {
                using TcpClient connection = await _listener.AcceptTcpClientAsync(_stop.Token);
                await using NetworkStream stream = connection.GetStream();
                using StreamReader reader = new(stream, leaveOpen: true);
                string? line = await reader.ReadLineAsync(_stop.Token);
                lock (_requests)
                {
                    _requests.Add(line ?? string.Empty);
                }

                while (!string.IsNullOrEmpty(await reader.ReadLineAsync(_stop.Token)))
                {
                    // The headers of the request.
                }

                await stream.WriteAsync(
                    "HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nok"u8.ToArray(),
                    _stop.Token);
            }
        }
    }
}
