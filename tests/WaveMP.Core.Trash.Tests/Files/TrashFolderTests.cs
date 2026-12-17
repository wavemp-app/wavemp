using AwesomeAssertions;
using WaveMP.Core.Scanning.Discoveries;
using WaveMP.Core.Trash.Files;

namespace WaveMP.Core.Trash.Tests.Files;

[TestFixture]
public class TrashFolderTests
{
    [Test]
    public void Name_IsSkippedByTheScanAndTheFileWatcher()
    {
        IgnoredNames.IsIgnored(TrashFolder.Name).Should().BeTrue();
        IgnoredNames.IsIgnoredPath(TrashFolder.Name + "/20261216T101500Z-3f2a9c1b/Band/Song.mp3").Should().BeTrue();
    }

    [Test]
    public void NewMoveName_NamesTheTimeOfTheMoveInUtc()
    {
        DateTimeOffset now = new(2026, 12, 16, 11, 15, 0, TimeSpan.FromHours(1));

        string name = TrashFolder.NewMoveName(now);

        name.Should().MatchRegex("^20261216T101500Z-[0-9a-f]{8}$");
        TrashFolder.TimeOfMove(name).Should().Be(new DateTimeOffset(2026, 12, 16, 10, 15, 0, TimeSpan.Zero));
        TrashFolder.NewMoveName(now).Should().NotBe(name);
    }

    [TestCase("Band")]
    [TestCase("20261216T101500Z")]
    [TestCase("20261216T101500Z-3F2A9C1B")]
    [TestCase("20261399T101500Z-3f2a9c1b")]
    public void TimeOfMove_OtherNames_AreNotMovesOfWaveMp(string name)
    {
        TrashFolder.TimeOfMove(name).Should().BeNull();
    }

    [TestCase("20261216T101500Z-3f2a9c1b/Band/Album/cover.png", "20261216T101500Z-3f2a9c1b", "Band/Album/cover.png")]
    [TestCase("move/Song.mp3", "move", "Song.mp3")]
    [TestCase("Song.mp3", null, "Song.mp3")]
    public void PathsInTheTrash_SplitIntoTheMoveAndTheOriginalPath(string trashPath, string? move, string original)
    {
        TrashFolder.MoveNameOf(trashPath).Should().Be(move);
        TrashFolder.OriginalPathOf(trashPath).Should().Be(original);
    }

    [TestCase(".wavemp-trash", true)]
    [TestCase(".wavemp-trash/move/Song.mp3", true)]
    [TestCase(".WaveMP-Trash/Song.mp3", true)]
    [TestCase(".wavemp-trash-old/Song.mp3", false)]
    [TestCase("Band/.wavemp-trash/Song.mp3", false)]
    public void IsInside_TheTrashFolderOfTheSource(string path, bool expected)
    {
        TrashFolder.IsInside(path).Should().Be(expected);
    }
}
