using AwesomeAssertions;
using WaveMP.Core.Radio.Genres;
using WaveMP.Data.Texts;

namespace WaveMP.Core.Radio.Tests.Genres;

[TestFixture]
public class GenreFamiliesTests
{
    [TestCase("Metal", "Metal", GenreDistance.Same)]
    [TestCase("Metal", "Industrial Metal", GenreDistance.Close)]
    [TestCase("Metal", "Alternative Metal", GenreDistance.Close)]
    [TestCase("Metal", "Hard Rock", GenreDistance.Close)]
    [TestCase("Industrial Metal", "Neue Deutsche Härte", GenreDistance.Close)]
    [TestCase("Metal", "Alternative Pop", GenreDistance.Far)]
    [TestCase("Metal", "Alternative", GenreDistance.Far)]
    [TestCase("Metal", "Pop", GenreDistance.Far)]
    [TestCase("Metal", "Jazz", GenreDistance.Far)]
    [TestCase("Alternative", "Alternative Rock", GenreDistance.Close)]
    [TestCase("Alternative", "Indie", GenreDistance.Close)]
    [TestCase("Rock", "Hard Rock", GenreDistance.Close)]
    [TestCase("Pop", "Dance Pop", GenreDistance.Close)]
    [TestCase("Electronic", "Deep House", GenreDistance.Close)]
    [TestCase("Electronic", "Classical", GenreDistance.Far)]
    [TestCase("Hip-Hop", "Rap", GenreDistance.Close)]
    [TestCase("R&B", "Soul", GenreDistance.Close)]
    [TestCase("Metal", "Gibberish Noises", GenreDistance.Unknown)]
    public void Between_TwoGenres_TellsHowFarTheyAre(string first, string second, GenreDistance expected)
    {
        GenreFamilies.Between(NameKeys.Of(first), NameKeys.Of(second)).Should().Be(expected);
        GenreFamilies.Between(NameKeys.Of(second), NameKeys.Of(first)).Should().Be(expected);
    }

    [TestCase(null)]
    [TestCase("")]
    public void Between_NoGenre_IsUnknown(string? genre)
    {
        GenreFamilies.Between("metal", genre).Should().Be(GenreDistance.Unknown);
    }

    [TestCase("Symphonic Black Metal", "heavy")]
    [TestCase("Deutschrock", "rock")]
    [TestCase("Melodic Punk", "punk")]
    [TestCase("Swedish Pop", "pop")]
    [TestCase("Soulful House", "electronic")]
    [TestCase("Deutschrap", "hiphop")]
    public void Of_GenreThatIsNotListed_IsPlacedByTheWordsOfItsName(string genre, string family)
    {
        GenreFamilies.Of(NameKeys.Of(genre)).Should().Contain(family);
    }

    [TestCase("Music")]
    [TestCase("Gibberish Noises")]
    [TestCase(null)]
    public void IsKnown_GenreWithoutFamily_IsFalse(string? genre)
    {
        GenreFamilies.IsKnown(NameKeys.Of(genre)).Should().BeFalse();
    }
}
