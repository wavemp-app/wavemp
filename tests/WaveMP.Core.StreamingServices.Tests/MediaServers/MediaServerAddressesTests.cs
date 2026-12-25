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
    [TestCase("http://[::1]:4533", "http://[::1]:4533/")]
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
