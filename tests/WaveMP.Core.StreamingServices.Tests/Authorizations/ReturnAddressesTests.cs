using AwesomeAssertions;
using WaveMP.Core.StreamingServices.Authorizations;

namespace WaveMP.Core.StreamingServices.Tests.Authorizations;

/// <summary>
/// The return address of a sign-in: the origin of the client with the path the server fixes.
/// </summary>
[TestFixture]
public class ReturnAddressesTests
{
    private const string Path = "/settings/streaming/youtube";

    [TestCase("https://wavemp.example/settings/streaming/youtube", "https://wavemp.example/settings/streaming/youtube")]
    [TestCase(
        "https://WAVEMP.example:443/settings/streaming/youtube",
        "https://wavemp.example/settings/streaming/youtube")]
    [TestCase("http://localhost:5173/settings/streaming/youtube", "http://localhost:5173/settings/streaming/youtube")]
    [TestCase("http://127.0.0.1:8080/settings/streaming/youtube", "http://127.0.0.1:8080/settings/streaming/youtube")]
    [TestCase("https://[fd00::5]:8443/settings/streaming/youtube", "https://[fd00::5]:8443/settings/streaming/youtube")]
    public void Of_OriginWithTheFixedPath_IsTheReturnAddress(string value, string expected)
    {
        ReturnAddresses.Of(value, Path).Should().Be(expected);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not an address")]
    [TestCase("/settings/streaming/youtube")]
    [TestCase("https://wavemp.example")]
    [TestCase("https://wavemp.example/")]
    [TestCase("https://wavemp.example/callback")]
    [TestCase("https://wavemp.example/settings/streaming/youtube/")]
    [TestCase("https://wavemp.example/settings/streaming/YouTube")]
    [TestCase("https://wavemp.example/settings/streaming/youtube/../../admin")]
    [TestCase("https://wavemp.example/settings/streaming/youtube?")]
    [TestCase("https://wavemp.example/settings/streaming/youtube?code=1")]
    [TestCase("https://wavemp.example/settings/streaming/youtube#")]
    [TestCase("https://wavemp.example/settings/streaming/youtube#state")]
    [TestCase("https://anna@wavemp.example/settings/streaming/youtube")]
    [TestCase("https://anna:secret@wavemp.example/settings/streaming/youtube")]
    [TestCase("ftp://wavemp.example/settings/streaming/youtube")]
    [TestCase("javascript:alert(1)//settings/streaming/youtube")]
    [TestCase("file:///settings/streaming/youtube")]
    public void Of_AnotherPathOrMoreParts_IsNull(string? value)
    {
        ReturnAddresses.Of(value, Path).Should().BeNull();
    }
}
