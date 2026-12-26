using AwesomeAssertions;
using WaveMP.Core.StreamingServices.MediaServers;

namespace WaveMP.Core.StreamingServices.Tests.MediaServers;

[TestFixture]
public class MediaServerAddressesTests
{
    [TestCase("http://192.168.1.10:32400", "http://192.168.1.10:32400/")]
    [TestCase("192.168.1.10:32400", "http://192.168.1.10:32400/")]
    [TestCase("  jellyfin:8096/  ", "http://jellyfin:8096/")]
    [TestCase("https://music.example.com/navidrome", "https://music.example.com/navidrome/")]
    [TestCase("https://music.example.com/navidrome/", "https://music.example.com/navidrome/")]
    [TestCase("HTTPS://Music.Example.com:443/a/b", "https://music.example.com/a/b/")]
    [TestCase("http://[fd12:3456::1]:4533", "http://[fd12:3456::1]:4533/")]
    [TestCase("10.0.0.5:8096", "http://10.0.0.5:8096/")]
    [TestCase("http://172.18.0.5:4533", "http://172.18.0.5:4533/")]
    [TestCase("http://100.64.0.1:32400", "http://100.64.0.1:32400/")]
    public void Parse_Address_ReturnsTheBaseAddressWithASlash(string text, string expected)
    {
        Uri? address = MediaServerAddresses.Parse(text);

        address.Should().NotBeNull();
        address!.AbsoluteUri.Should().Be(expected);
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("ftp://server/music")]
    [TestCase("file:///music")]
    [TestCase("http://user:password@server:32400")]
    [TestCase("http://server:32400/?X-Plex-Token=abc")]
    [TestCase("http://server:32400/#start")]
    [TestCase("http://")]
    [TestCase("javascript:alert(1)")]
    public void Parse_NoUsableAddress_ReturnsNull(string text)
    {
        MediaServerAddresses.Parse(text).Should().BeNull();
    }

    // The server itself as a name and as loopback in every form, the addresses of the system: unspecified,
    // link-local with the metadata service of clouds, multicast, broadcast and reserved, and IPv6 addresses that carry
    // such an address.
    [TestCase("localhost:32400")]
    [TestCase("http://LOCALHOST:32400")]
    [TestCase("http://localhost.:32400")]
    [TestCase("http://plex.localhost")]
    [TestCase("http://127.0.0.1:32400")]
    [TestCase("http://127.0.0.1.:32400")]
    [TestCase("http://127.1:32400")]
    [TestCase("http://2130706433:32400")]
    [TestCase("http://0x7f000001:32400")]
    [TestCase("http://0x7f.0.0.1:32400")]
    [TestCase("http://0177.0.0.1:32400")]
    [TestCase("http://[::1]:4533")]
    [TestCase("http://[::ffff:127.0.0.1]:4533")]
    [TestCase("http://[::ffff:7f00:1]:4533")]
    [TestCase("http://[::]:4533")]
    [TestCase("http://0.0.0.0:4533")]
    [TestCase("http://169.254.169.254")]
    [TestCase("http://[::ffff:169.254.169.254]")]
    [TestCase("http://[fe80::1]:8096")]
    [TestCase("http://224.0.0.1")]
    [TestCase("http://255.255.255.255")]
    [TestCase("http://[ff02::1]")]
    [TestCase("http://[fd00:ec2::254]")]
    [TestCase("http://[64:ff9b::a9fe:a9fe]")]
    [TestCase("http://[2002:7f00:1::1]")]
    public void Parse_AddressOfTheServerItselfOrOfTheSystem_ReturnsNull(string text)
    {
        MediaServerAddresses.Parse(text).Should().BeNull();
    }

    [Test]
    public void Parse_TooLong_ReturnsNull()
    {
        string address = "http://server/" + new string('a', MediaServerAddresses.MaxLength);

        MediaServerAddresses.Parse(address).Should().BeNull();
    }

    [Test]
    public void KeyOf_SameServer_IsTheSameShortKeyAndDiffersByKind()
    {
        string plex = MediaServerAddresses.KeyOf(MediaServerKind.Plex, "machine-1");

        plex.Should().MatchRegex("^[0-9a-f]{16}$");
        MediaServerAddresses.KeyOf(MediaServerKind.Plex, "machine-1").Should().Be(plex);
        MediaServerAddresses.KeyOf(MediaServerKind.Plex, "machine-2").Should().NotBe(plex);
        MediaServerAddresses.KeyOf(MediaServerKind.Jellyfin, "machine-1").Should().NotBe(plex);
        MediaServerAddresses.SourceIdOf(plex, "42").Should().Be(plex + ":42");
    }
}
