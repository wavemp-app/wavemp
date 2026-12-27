using AwesomeAssertions;
using WaveMP.Core.Radio.Genres;

namespace WaveMP.Core.Radio.Tests.Genres;

[TestFixture]
public class GenreNeighborhoodTests
{
    [Test]
    public void Of_SongsOfTheSeed_TakesTheGenresOfAtLeastATenthOfThem()
    {
        string?[] songs = [.. Enumerable.Repeat("industrialmetal", 16), "metal", "metal", "pop", null, null];

        var neighborhood = GenreNeighborhood.Of(songs);

        // A single mistagged pop song of 19 songs with a genre does not count.
        neighborhood.Genres.Should().BeEquivalentTo("industrialmetal", "metal");
        neighborhood.DistanceOf("pop").Should().Be(GenreDistance.Far);
        neighborhood.DistanceOf("metal").Should().Be(GenreDistance.Same);
        neighborhood.DistanceOf("hardrock").Should().Be(GenreDistance.Close);
    }

    [Test]
    public void DistanceOf_SongWithoutGenreOrOfAnUnknownGenre_IsUnknown()
    {
        var neighborhood = GenreNeighborhood.Of(["metal"]);

        neighborhood.IsOpen.Should().BeFalse();
        neighborhood.DistanceOf(null).Should().Be(GenreDistance.Unknown);
        neighborhood.DistanceOf("gibberishnoises").Should().Be(GenreDistance.Unknown);
    }

    [Test]
    public void Of_SeedWithoutKnownGenre_IsOpen()
    {
        var neighborhood = GenreNeighborhood.Of(["gibberishnoises", null]);

        neighborhood.IsOpen.Should().BeTrue();
        neighborhood.DistanceOf("gibberishnoises").Should().Be(GenreDistance.Same);
        neighborhood.DistanceOf("pop").Should().Be(GenreDistance.Unknown);
        GenreNeighborhood.Of([null, null]).IsOpen.Should().BeTrue();
    }
}
