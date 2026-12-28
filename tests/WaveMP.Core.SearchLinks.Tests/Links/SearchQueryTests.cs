using AwesomeAssertions;
using WaveMP.Core.SearchLinks.Links;

namespace WaveMP.Core.SearchLinks.Tests.Links;

[TestFixture]
public class SearchQueryTests
{
    [TestCase("Artist", "Title", "Artist Title")]
    [TestCase(null, "Title", "Title")]
    [TestCase("  ", "Title", "Title")]
    [TestCase(" The  Band ", " Long \t Title ", "The Band Long Title")]
    public void Of_ArtistAndTitle_AreSeparatedByOneSpace(string? artist, string title, string expected)
    {
        SearchQuery.Of(artist, title).Should().Be(expected);
    }
}
