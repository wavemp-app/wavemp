using AwesomeAssertions;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Data.Projections;

namespace WaveMP.Core.Playlists.Tests.Imports;

[TestFixture]
public class ImportedSongPathsTests
{
    private static readonly Guid _opening = Guid.CreateVersion7();
    private static readonly Guid _otherOpening = Guid.CreateVersion7();
    private static readonly Guid _ballad = Guid.CreateVersion7();

    private static readonly LibraryFileRow[] _files =
    [
        new(_opening, "Alpha Band/First Album/01 - Opening.mp3"),
        new(_otherOpening, "Alpha Band/Live/01 - Opening.mp3"),
        new(_ballad, "Beta Singer/Second Album/01 - Ballad.m4a"),
    ];

    [TestCase(@"D:\Musik\Alpha Band\First Album\01 - Opening.mp3")]
    [TestCase("file:///home/me/music/Alpha%20Band/First%20Album/01%20-%20Opening.mp3")]
    [TestCase("../First Album/01 - OPENING.MP3")]
    public void Find_PathEndingWithTheFolderAndNameOfAFile_FindsItsTrack(string path)
    {
        ImportedSongPaths.Find(path, _files).Should().Be(_opening);
    }

    [Test]
    public void Find_UniqueFileName_FindsItsTrack()
    {
        ImportedSongPaths.Find("01 - Ballad.m4a", _files).Should().Be(_ballad);
    }

    [TestCase("01 - Opening.mp3")]
    [TestCase("http://example.invalid/Alpha Band/First Album/01 - Opening")]
    [TestCase("/other/Missing.mp3")]
    public void Find_AmbiguousOrUnknownPath_FindsNothing(string path)
    {
        ImportedSongPaths.Find(path, _files).Should().BeNull();
    }
}
