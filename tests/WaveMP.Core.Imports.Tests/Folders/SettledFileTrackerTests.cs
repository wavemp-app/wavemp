using AwesomeAssertions;
using WaveMP.Core.Imports.Folders;

namespace WaveMP.Core.Imports.Tests.Folders;

/// <summary>
/// A file of the import folder is complete once its size and time of change stayed the same for the settle time.
/// </summary>
[TestFixture]
public class SettledFileTrackerTests
{
    private static readonly TimeSpan _settle = TimeSpan.FromSeconds(5);
    private static readonly DateTimeOffset _start = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTime _written = new(2026, 12, 17, 9, 59, 0, DateTimeKind.Utc);

    [Test]
    public void Observe_NewFile_IsNotHandedOutBeforeTheSettleTime()
    {
        SettledFileTracker tracker = new(_settle);
        ImportFolderFile file = new("Album/Song.mp3", 100, _written);

        tracker.Observe([file], _start).Should().BeEmpty();
        tracker.Observe([file], _start + TimeSpan.FromSeconds(4)).Should().BeEmpty();
        tracker.NextDue().Should().Be(_start + _settle);
    }

    [Test]
    public void Observe_FileThatKeptItsSize_IsHandedOutOnce()
    {
        SettledFileTracker tracker = new(_settle);
        ImportFolderFile file = new("Song.mp3", 100, _written);
        tracker.Observe([file], _start);

        tracker.Observe([file], _start + _settle).Should().Equal(file);
        tracker.Observe([file], _start + _settle * 3).Should().BeEmpty();
        tracker.NextDue().Should().BeNull();
    }

    [Test]
    public void Observe_FileThatStillGrows_WaitsUntilItStops()
    {
        SettledFileTracker tracker = new(_settle);
        tracker.Observe([new ImportFolderFile("Video.mkv", 100, _written)], _start);

        IReadOnlyList<ImportFolderFile> grown = tracker.Observe(
            [new ImportFolderFile("Video.mkv", 200, _written.AddSeconds(5))],
            _start + _settle);
        ImportFolderFile complete = new("Video.mkv", 200, _written.AddSeconds(5));
        IReadOnlyList<ImportFolderFile> early = tracker.Observe(
            [complete],
            _start + (_settle * 2) - TimeSpan.FromSeconds(1));
        IReadOnlyList<ImportFolderFile> settled = tracker.Observe([complete], _start + _settle * 2);

        grown.Should().BeEmpty();
        early.Should().BeEmpty();
        settled.Should().Equal(complete);
    }

    [Test]
    public void Observe_FileWithANewTimeOfChange_WaitsAgain()
    {
        SettledFileTracker tracker = new(_settle);
        tracker.Observe([new ImportFolderFile("Song.mp3", 100, _written)], _start);

        tracker.Observe([new ImportFolderFile("Song.mp3", 100, _written.AddSeconds(1))], _start + _settle)
            .Should().BeEmpty();
    }

    [Test]
    public void Observe_FileThatChangesAfterItWasHandedOut_IsHandedOutAgainOnceItSettled()
    {
        SettledFileTracker tracker = new(_settle);
        ImportFolderFile first = new("Song.mp3", 100, _written);
        tracker.Observe([first], _start);
        tracker.Observe([first], _start + _settle);
        ImportFolderFile copiedAgain = new("Song.mp3", 300, _written.AddMinutes(1));

        tracker.Observe([copiedAgain], _start + _settle * 2).Should().BeEmpty();
        tracker.Observe([copiedAgain], _start + _settle * 3).Should().Equal(copiedAgain);
    }

    [Test]
    public void Observe_FileThatIsGone_IsForgotten()
    {
        SettledFileTracker tracker = new(_settle);
        ImportFolderFile file = new("Song.mp3", 100, _written);
        tracker.Observe([file], _start);
        tracker.Observe([], _start + TimeSpan.FromSeconds(1));

        tracker.Observe([file], _start + _settle).Should().BeEmpty("it came back and has to settle again");
        tracker.Observe([file], _start + _settle * 2).Should().Equal(file);
    }

    [Test]
    public void Retry_FileHandedOut_HandsItOutAtTheNextLook()
    {
        SettledFileTracker tracker = new(_settle);
        ImportFolderFile file = new("Song.mp3", 100, _written);
        tracker.Observe([file], _start);
        tracker.Observe([file], _start + _settle);

        tracker.Retry(file.RelativePath);

        tracker.Observe([file], _start + _settle * 2).Should().Equal(file);
    }
}
