using AwesomeAssertions;
using WaveMP.Core.Imports.Files;
using WaveMP.Core.Imports.Options;

namespace WaveMP.Core.Imports.Tests.Files;

[TestFixture]
public class ImportFileNamesTests
{
    [TestCase("Song.flac", "Song.flac")]
    [TestCase("  Song.flac  ", "Song.flac")]
    [TestCase("C:\\Users\\Me\\Music\\Song.mp3", "Song.mp3")]
    [TestCase("folder/sub/Song.mp3", "Song.mp3")]
    [TestCase("So\u0000ng\u001f.mp3", "Song.mp3")]
    [TestCase("Cafe\u0301.mp3", "Caf\u00e9.mp3")]
    public void Clean_Name_KeepsOnlyTheCleanLastPart(string fileName, string expected)
    {
        ImportFileNames.Clean(fileName).Should().Be(expected);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase(".")]
    [TestCase("..")]
    [TestCase("folder/")]
    public void Clean_NoUsableName_ReturnsNull(string? fileName)
    {
        ImportFileNames.Clean(fileName).Should().BeNull();
    }

    [Test]
    public void Clean_LongName_CutsTheBaseNameAndKeepsTheExtension()
    {
        string name = new string('a', 300) + ".flac";

        string cleaned = ImportFileNames.Clean(name)!;

        cleaned.Length.Should().Be(ImportLimits.MaxFileNameLength);
        cleaned.Should().EndWith(".flac");
    }

    [Test]
    public void Clean_LongNameEndingInASurrogatePair_DoesNotSplitIt()
    {
        string name = new string('a', ImportLimits.MaxFileNameLength - 5) + "\U0001F3B5\U0001F3B5\U0001F3B5.mp3";

        string cleaned = ImportFileNames.Clean(name)!;

        cleaned.Length.Should().BeLessThanOrEqualTo(ImportLimits.MaxFileNameLength);
        char.IsHighSurrogate(cleaned[^5]).Should().BeFalse();
        cleaned.Should().EndWith(".mp3");
    }
}
