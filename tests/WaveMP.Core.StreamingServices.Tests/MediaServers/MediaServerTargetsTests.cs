using System.Net;
using System.Net.Sockets;
using AwesomeAssertions;
using WaveMP.Core.StreamingServices.MediaServers;

namespace WaveMP.Core.StreamingServices.Tests.MediaServers;

/// <summary>
/// The targets of the requests to media servers with a simulated resolver, network interfaces and connections: the
/// home network, other containers and the internet are reached, the server itself, the addresses of the system and the
/// database never, whatever a name resolves to and however an address is written, and a connection goes only to the
/// addresses that were checked.
/// </summary>
[TestFixture]
public class MediaServerTargetsTests
{
    private const string ServerHost = "media.home";
    private const string DatabaseHost = "wavemp-db";
    private const int Port = 32400;

    private readonly List<(IPAddress[] Addresses, int Port)> _connections = [];
    private readonly List<string> _lookups = [];
    private Func<string, int, IPAddress[]> _answer = null!;
    private IPAddress[] _own = [];
    private int _ownReads;

    [SetUp]
    public void SetUp()
    {
        _connections.Clear();
        _lookups.Clear();
        _own = [IPAddress.Parse("172.18.0.3"), IPAddress.Parse("fd00:d0c::3"), IPAddress.Loopback];
        _ownReads = 0;
        _answer = (host, _) => host == DatabaseHost ? [IPAddress.Parse("172.18.0.2")] : [];
    }

    // Loopback, "this network" and unspecified, link-local with the metadata service, multicast, reserved and
    // broadcast, the metadata service in IPv6.
    [TestCase("127.0.0.1")]
    [TestCase("127.12.34.56")]
    [TestCase("::1")]
    [TestCase("0.0.0.0")]
    [TestCase("0.1.2.3")]
    [TestCase("::")]
    [TestCase("169.254.169.254")]
    [TestCase("169.254.1.1")]
    [TestCase("fe80::1")]
    [TestCase("fe80::1%3")]
    [TestCase("224.0.0.1")]
    [TestCase("239.255.255.250")]
    [TestCase("ff02::1")]
    [TestCase("240.0.0.1")]
    [TestCase("255.255.255.255")]
    [TestCase("fd00:ec2::254")]

    // IPv6 addresses that carry a refused IPv4 address: IPv4-mapped, NAT64, IPv4-compatible and 6to4.
    [TestCase("::ffff:127.0.0.1")]
    [TestCase("::ffff:169.254.169.254")]
    [TestCase("64:ff9b::7f00:1")]
    [TestCase("64:ff9b::a9fe:a9fe")]
    [TestCase("::127.0.0.1")]
    [TestCase("::a9fe:a9fe")]
    [TestCase("2002:7f00:1::1")]
    [TestCase("2002:a9fe:a9fe::1")]
    public async Task ConnectAsync_NameResolvesToAnAddressOfTheSystem_IsRefusedWithoutConnecting(string address)
    {
        _answer = Resolving(ServerHost, IPAddress.Parse(address));

        Func<Task> connect = () => Targets().ConnectAsync(new DnsEndPoint(ServerHost, Port), default).AsTask();

        await connect.Should().ThrowAsync<HttpRequestException>();
        _connections.Should().BeEmpty();
    }

    // The home network, the shared addresses of carriers and VPNs, local IPv6 addresses, other containers of the
    // Docker network and the internet.
    [TestCase("10.0.0.5")]
    [TestCase("172.16.0.1")]
    [TestCase("172.18.0.5")]
    [TestCase("172.31.255.254")]
    [TestCase("192.168.1.10")]
    [TestCase("100.64.0.1")]
    [TestCase("fc00::1")]
    [TestCase("fd12:3456::1")]
    [TestCase("::ffff:192.168.1.10")]
    [TestCase("8.8.8.8")]
    [TestCase("2001:db8::1")]
    [TestCase("2a00:1450:4001:80b::200e")]
    public async Task ConnectAsync_NameResolvesToTheHomeNetworkOrTheInternet_ConnectsToExactlyThatAddress(
        string address)
    {
        _answer = Resolving(ServerHost, IPAddress.Parse(address));

        await using Stream stream = await Targets().ConnectAsync(new DnsEndPoint(ServerHost, Port), default);

        _connections.Should().ContainSingle();
        _connections[0].Addresses.Should().Equal(IPAddress.Parse(address));
        _connections[0].Port.Should().Be(Port);
    }

    [Test]
    public async Task ConnectAsync_OneOfTheAddressesOfTheNameIsRefused_IsRefused()
    {
        _answer = Resolving(ServerHost, IPAddress.Parse("192.168.1.10"), IPAddress.Parse("127.0.0.1"));

        Func<Task> connect = () => Targets().ConnectAsync(new DnsEndPoint(ServerHost, Port), default).AsTask();

        await connect.Should().ThrowAsync<HttpRequestException>();
        _connections.Should().BeEmpty();
    }

    [Test]
    public async Task ConnectAsync_NameThatResolvesToLoopbackTheSecondTime_ConnectsOnlyToTheCheckedAddress()
    {
        int serverLookups = 0;
        _answer = (host, _) => host == ServerHost
            ? [++serverLookups == 1 ? IPAddress.Parse("192.168.1.10") : IPAddress.Loopback]
            : [];
        MediaServerTargets targets = Targets();

        await using Stream first = await targets.ConnectAsync(new DnsEndPoint(ServerHost, Port), default);
        Func<Task> second = () => targets.ConnectAsync(new DnsEndPoint(ServerHost, Port), default).AsTask();

        await second.Should().ThrowAsync<HttpRequestException>();
        serverLookups.Should().Be(2, "every connection resolves the name once and uses that answer");
        _connections.Should().ContainSingle();
        _connections[0].Addresses.Should().Equal(IPAddress.Parse("192.168.1.10"));
    }

    [TestCase("172.18.0.2")]
    [TestCase("::ffff:172.18.0.2")]
    [TestCase("64:ff9b::ac12:2")]
    public async Task ConnectAsync_AddressOfTheDatabase_IsRefused(string address)
    {
        _answer = (host, _) => host switch
        {
            DatabaseHost => [IPAddress.Parse("172.18.0.2")],
            ServerHost => [IPAddress.Parse(address)],
            _ => [],
        };

        Func<Task> connect = () => Targets().ConnectAsync(new DnsEndPoint(ServerHost, Port), default).AsTask();

        await connect.Should().ThrowAsync<HttpRequestException>();
        _connections.Should().BeEmpty();
    }

    [Test]
    public async Task ConnectAsync_DatabaseMovedToAnotherAddress_IsResolvedAtEveryCheck()
    {
        string database = "172.18.0.2";
        _answer = (host, _) => host switch
        {
            DatabaseHost => [IPAddress.Parse(database)],
            ServerHost => [IPAddress.Parse("172.18.0.7")],
            _ => [],
        };
        MediaServerTargets targets = Targets();

        await using Stream before = await targets.ConnectAsync(new DnsEndPoint(ServerHost, Port), default);
        database = "172.18.0.7";
        Func<Task> after = () => targets.ConnectAsync(new DnsEndPoint(ServerHost, Port), default).AsTask();

        await after.Should().ThrowAsync<HttpRequestException>();
        _connections.Should().ContainSingle();
        _lookups.Count(host => host == DatabaseHost).Should().Be(2);
    }

    [TestCase("172.18.0.3")]
    [TestCase("::ffff:172.18.0.3")]
    [TestCase("fd00:d0c::3")]
    public async Task ConnectAsync_AddressOfTheServerItself_IsRefused(string address)
    {
        _answer = Resolving(ServerHost, IPAddress.Parse(address));

        Func<Task> connect = () => Targets().ConnectAsync(new DnsEndPoint(ServerHost, Port), default).AsTask();

        await connect.Should().ThrowAsync<HttpRequestException>();
        _connections.Should().BeEmpty();
    }

    [Test]
    public async Task ConnectAsync_NewAddressOfTheServer_IsReadAtEveryCheck()
    {
        _answer = Resolving(ServerHost, IPAddress.Parse("172.18.0.9"));
        MediaServerTargets targets = Targets();

        await using Stream before = await targets.ConnectAsync(new DnsEndPoint(ServerHost, Port), default);
        _own = [.. _own, IPAddress.Parse("172.18.0.9")];
        Func<Task> after = () => targets.ConnectAsync(new DnsEndPoint(ServerHost, Port), default).AsTask();

        await after.Should().ThrowAsync<HttpRequestException>();
        _ownReads.Should().Be(2);
        _connections.Should().ContainSingle();
    }

    [Test]
    public async Task ConnectAsync_UnknownName_FailsLikeAServerThatCannotBeReached()
    {
        _answer = (_, _) => throw new SocketException((int)SocketError.HostNotFound);

        Func<Task> connect = () => Targets().ConnectAsync(new DnsEndPoint(ServerHost, Port), default).AsTask();

        await connect.Should().ThrowAsync<HttpRequestException>();
        _connections.Should().BeEmpty();
    }

    [Test]
    public async Task ConnectAsync_NameWithoutAddresses_IsRefused()
    {
        Func<Task> connect = () => Targets().ConnectAsync(new DnsEndPoint(ServerHost, Port), default).AsTask();

        await connect.Should().ThrowAsync<HttpRequestException>();
        _connections.Should().BeEmpty();
    }

    // Literal addresses in other forms, as the resolver of the system reads them: decimal, octal, hexadecimal,
    // shortened, with a trailing dot and IPv4-mapped.
    [TestCase("2130706433")]
    [TestCase("0x7f000001")]
    [TestCase("0x7f.0.0.1")]
    [TestCase("0177.0.0.1")]
    [TestCase("127.1")]
    [TestCase("0")]
    [TestCase("::ffff:7f00:1")]
    [TestCase("::ffff:127.0.0.1")]
    [TestCase("[::1]")]
    public async Task ConnectAsync_LiteralAddressOfTheServerInAnotherForm_IsRefused(string host)
    {
        MediaServerTargets targets = new(
            Dns.GetHostAddressesAsync,
            () => _own,
            () => [],
            (addresses, port, _) =>
            {
                _connections.Add((addresses, port));
                return ValueTask.FromResult<Stream>(new MemoryStream());
            });

        Func<Task> connect = () => targets.ConnectAsync(new DnsEndPoint(host, Port), default).AsTask();

        await connect.Should().ThrowAsync<HttpRequestException>();
        _connections.Should().BeEmpty();
    }

    [Test]
    public void CreateHandler_Requests_UseNoProxyAndFollowNoRedirect()
    {
        using SocketsHttpHandler handler = Targets().CreateHandler();

        handler.UseProxy.Should().BeFalse();
        handler.Proxy.Should().BeNull();
        handler.AllowAutoRedirect.Should().BeFalse();
        handler.UseCookies.Should().BeFalse();
        handler.Credentials.Should().BeNull();
        handler.ConnectCallback.Should().NotBeNull();
    }

    [TestCase("http://192.168.1.10:32400/", true)]
    [TestCase("http://jellyfin:8096/", true)]
    [TestCase("https://music.example.com/navidrome/", true)]
    [TestCase("http://10.0.0.5/", true)]
    [TestCase("http://[fd12:3456::1]:4533/", true)]
    [TestCase("http://localhost:32400/", false)]
    [TestCase("http://LOCALHOST:32400/", false)]
    [TestCase("http://localhost.:32400/", false)]
    [TestCase("http://media.localhost/", false)]
    [TestCase("http://127.0.0.1/", false)]
    [TestCase("http://127.0.0.1./", false)]
    [TestCase("http://2130706433/", false)]
    [TestCase("http://0x7f.1/", false)]
    [TestCase("http://0177.0.0.1/", false)]
    [TestCase("http://[::1]/", false)]
    [TestCase("http://[::ffff:127.0.0.1]/", false)]
    [TestCase("http://169.254.169.254/", false)]
    [TestCase("http://[fe80::1]/", false)]
    [TestCase("http://0.0.0.0/", false)]
    [TestCase("http://[::]/", false)]
    [TestCase("http://224.0.0.1/", false)]
    [TestCase("http://255.255.255.255/", false)]
    [TestCase("http://[fd00:ec2::254]/", false)]
    public void IsAllowedHost_Address_IsAllowedUnlessItNamesTheSystem(string address, bool allowed)
    {
        MediaServerTargets.IsAllowedHost(new Uri(address)).Should().Be(allowed);
    }

    [TestCase(null, new string[0])]
    [TestCase("", new string[0])]
    [TestCase("wavemp-db", new[] { "wavemp-db" })]
    [TestCase("wavemp-db:5432", new[] { "wavemp-db" })]
    [TestCase("db1, db2:5433", new[] { "db1", "db2" })]
    [TestCase("[fd00::5]:5432", new[] { "fd00::5" })]
    [TestCase("fd00::5", new[] { "fd00::5" })]
    [TestCase("/var/run/postgresql", new string[0])]
    public void HostsOf_SettingOfTheDatabase_NamesItsHosts(string? setting, string[] expected)
    {
        MediaServerTargets.HostsOf(setting).Should().Equal(expected);
    }

    private static Func<string, int, IPAddress[]> Resolving(string name, params IPAddress[] addresses)
    {
        return (host, _) => host switch
        {
            DatabaseHost => [IPAddress.Parse("172.18.0.2")],
            _ when host == name => addresses,
            _ => [],
        };
    }

    private MediaServerTargets Targets()
    {
        return new MediaServerTargets(
            (host, _) =>
            {
                _lookups.Add(host);
                return Task.FromResult(_answer(host, _lookups.Count));
            },
            () =>
            {
                _ownReads++;
                return _own;
            },
            () => [DatabaseHost],
            (addresses, port, _) =>
            {
                _connections.Add((addresses, port));
                return ValueTask.FromResult<Stream>(new MemoryStream());
            });
    }
}
