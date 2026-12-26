using System.Net;
using AwesomeAssertions;
using WaveMP.Core.Networking.Addresses;

namespace WaveMP.Core.Networking.Tests.Addresses;

/// <summary>
/// The rules of the addresses that requests of the server may connect to: the internet, the local network and the
/// addresses that are never a target, also when an IPv6 address carries an IPv4 address.
/// </summary>
[TestFixture]
public class NetworkAddressesTests
{
    [TestCase("127.0.0.1")]
    [TestCase("127.255.255.254")]
    [TestCase("0.0.0.0")]
    [TestCase("0.1.2.3")]
    [TestCase("169.254.169.254")]
    [TestCase("169.254.0.1")]
    [TestCase("224.0.0.1")]
    [TestCase("239.255.255.250")]
    [TestCase("240.0.0.1")]
    [TestCase("255.255.255.255")]
    [TestCase("::1")]
    [TestCase("::")]
    [TestCase("fe80::1")]
    [TestCase("febf::1")]
    [TestCase("ff02::1")]
    [TestCase("ff05::2")]
    [TestCase("fd00:ec2::254")]
    [TestCase("::ffff:127.0.0.1")]
    [TestCase("::ffff:169.254.169.254")]
    [TestCase("::ffff:0.0.0.0")]
    [TestCase("64:ff9b::7f00:1")]
    [TestCase("64:ff9b::a9fe:a9fe")]
    [TestCase("::127.0.0.1")]
    [TestCase("::a9fe:a9fe")]
    [TestCase("2002:7f00:1::1")]
    [TestCase("2002:a9fe:a9fe::1")]
    [TestCase("2002:e000:1::1")]
    public void ScopeOf_AddressThatIsNeverATarget_IsSpecial(string address)
    {
        NetworkAddresses.ScopeOf(IPAddress.Parse(address)).Should().Be(NetworkAddressScope.Special);
    }

    [TestCase("10.0.0.5")]
    [TestCase("10.255.255.255")]
    [TestCase("172.16.0.1")]
    [TestCase("172.31.255.254")]
    [TestCase("192.168.1.10")]
    [TestCase("100.64.0.1")]
    [TestCase("100.127.255.254")]
    [TestCase("198.18.0.1")]
    [TestCase("198.19.255.254")]
    [TestCase("fc00::1")]
    [TestCase("fd12:3456::1")]
    [TestCase("fec0::1")]
    [TestCase("::ffff:192.168.1.10")]
    [TestCase("64:ff9b::a00:5")]
    [TestCase("2002:c0a8:10a::1")]
    public void ScopeOf_AddressOfTheLocalNetwork_IsLocalNetwork(string address)
    {
        NetworkAddresses.ScopeOf(IPAddress.Parse(address)).Should().Be(NetworkAddressScope.LocalNetwork);
    }

    [TestCase("8.8.8.8")]
    [TestCase("1.1.1.1")]
    [TestCase("9.255.255.255")]
    [TestCase("11.0.0.1")]
    [TestCase("172.15.255.255")]
    [TestCase("172.32.0.1")]
    [TestCase("192.167.1.1")]
    [TestCase("100.63.255.255")]
    [TestCase("100.128.0.1")]
    [TestCase("169.253.1.1")]
    [TestCase("223.255.255.254")]
    [TestCase("2001:db8::1")]
    [TestCase("2a00:1450:4001:80b::200e")]
    [TestCase("64:ff9b::808:808")]
    [TestCase("2002:808:808::1")]
    public void ScopeOf_AddressOnTheInternet_IsInternet(string address)
    {
        NetworkAddresses.ScopeOf(IPAddress.Parse(address)).Should().Be(NetworkAddressScope.Internet);
    }

    [Test]
    public void ScopeOf_LinkLocalAddressWithScope_IsSpecial()
    {
        NetworkAddresses.ScopeOf(IPAddress.Parse("fe80::1%2")).Should().Be(NetworkAddressScope.Special);
    }

    [TestCase("::ffff:172.18.0.2", "172.18.0.2")]
    [TestCase("64:ff9b::ac12:2", "172.18.0.2")]
    [TestCase("::ac12:2", "172.18.0.2")]
    [TestCase("2002:ac12:2::1", "172.18.0.2")]
    [TestCase("fd00::5%3", "fd00::5")]
    [TestCase("172.18.0.2", "172.18.0.2")]
    [TestCase("2001:db8::1", "2001:db8::1")]
    public void Normalize_Address_IsTheAddressThatIsJudged(string address, string expected)
    {
        IPAddress normalized = NetworkAddresses.Normalize(IPAddress.Parse(address));

        normalized.Should().Be(IPAddress.Parse(expected));
    }

    [Test]
    public void EmbeddedIPv4_AddressWithoutIPv4_IsNull()
    {
        NetworkAddresses.EmbeddedIPv4(IPAddress.Parse("2001:db8::1")).Should().BeNull();
        NetworkAddresses.EmbeddedIPv4(IPAddress.Parse("192.168.1.10")).Should().BeNull();
        NetworkAddresses.EmbeddedIPv4(IPAddress.Parse("64:ff9b:1::a00:5")).Should().BeNull();
    }
}
