using AwesomeAssertions;
using WaveMP.Core.SearchLinks.Links;

namespace WaveMP.Core.SearchLinks.Tests.Links;

[TestFixture]
public class SearchLinkBuilderTests
{
    [TestCase("Daft Punk One More Time", "Daft%20Punk%20One%20More%20Time")]
    [TestCase("Simon & Garfunkel", "Simon%20%26%20Garfunkel")]
    [TestCase("C# Major?", "C%23%20Major%3F")]
    [TestCase("Die Ärzte Schrei nach Liebe", "Die%20%C3%84rzte%20Schrei%20nach%20Liebe")]
    [TestCase("Straße", "Stra%C3%9Fe")]
    [TestCase("\"Weird Al\" Yankovic 'Amish'", "%22Weird%20Al%22%20Yankovic%20%27Amish%27")]
    [TestCase("AC/DC Back in Black", "AC%2FDC%20Back%20in%20Black")]
    [TestCase("50% + 1=2", "50%25%20%2B%201%3D2")]
    public void Build_PlaceholderInTheQuery_EncodesTheTermsAsOneComponent(string query, string encoded)
    {
        SearchLinkBuilder.Build("https://shop.example/search?q={query}&type=all", query)
            .Should().Be($"https://shop.example/search?q={encoded}&type=all");
    }

    [Test]
    public void Build_PlaceholderInThePath_MakesASlashASpace()
    {
        SearchLinkBuilder.Build("https://open.example/search/{query}", "AC/DC Back in Black")
            .Should().Be("https://open.example/search/AC%20DC%20Back%20in%20Black");
    }

    [Test]
    public void Build_PlaceholderInThePath_EncodesTheOtherCharacters()
    {
        SearchLinkBuilder.Build("https://open.example/search/{query}", "Über & #1?")
            .Should().Be("https://open.example/search/%C3%9Cber%20%26%20%231%3F");
    }

    [Test]
    public void Build_PlaceholderSeveralTimes_ReplacesEach()
    {
        SearchLinkBuilder.Build("https://shop.example/?q={query}&again={query}", "a b")
            .Should().Be("https://shop.example/?q=a%20b&again=a%20b");
    }

    [Test]
    public void Build_ResultHasOnlyUrlCharactersAndKeepsTheTerms()
    {
        string url = SearchLinkBuilder.Build(
            "https://shop.example/search?q={query}",
            "Björk \"Jóga\" <live> & {more} #1");

        url.Should().MatchRegex("^[A-Za-z0-9._~:/?=%-]+$");
        Uri.TryCreate(url, UriKind.Absolute, out _).Should().BeTrue();
        Uri.UnescapeDataString(new Uri(url).Query).Should().Be("?q=Björk \"Jóga\" <live> & {more} #1");
    }
}
