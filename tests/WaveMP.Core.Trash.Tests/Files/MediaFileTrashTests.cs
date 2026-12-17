using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Metadata.Sources;
using WaveMP.Core.Trash.Files;
using WaveMP.Core.Trash.Tests.Fakes;
using WaveMP.Data.Entities;
using WaveMP.Testing.Files;

namespace WaveMP.Core.Trash.Tests.Files;

/// <summary>
/// Moves files of a media folder of the test into its trash. A file is never lost: if anything fails, every file is
/// where it was before.
/// </summary>
[TestFixture]
public class MediaFileTrashTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 16, 10, 15, 0, TimeSpan.Zero);

    private TemporaryDirectory _media = null!;
    private FakeSourceCatalog _sources = null!;
    private MediaSourceInfo _source = null!;
    private InMemoryTrashedFileRepository _repository = null!;
    private MediaFileTrash _trash = null!;

    [SetUp]
    public void SetUp()
    {
        _media = new TemporaryDirectory();
        _sources = new FakeSourceCatalog();
        _source = _sources.Add(_media.Path);
        _repository = new InMemoryTrashedFileRepository();
        TimeProvider clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(_now);
        _trash = new MediaFileTrash(
            _sources,
            _repository,
            new TrashLock(),
            clock,
            NullLogger<MediaFileTrash>.Instance);
        _media.CreateDirectory("Band/Album");
        File.WriteAllBytes(_media.Combine("Band/Album/01 Song.mp3"), [1, 2, 3]);
        File.WriteAllBytes(_media.Combine("Band/Album/cover.jpg"), [4, 5]);
    }

    [TearDown]
    public void TearDown()
    {
        _media.Dispose();
    }

    [Test]
    public async Task MoveAsync_Files_MovesThemTogetherBelowTheirOriginalPathsAndRecordsThem()
    {
        TrashMoveResult result = await _trash.MoveAsync(
            _source.Id,
            ["Band/Album/01 Song.mp3", "Band/Album/cover.jpg"],
            TrashReason.Deleted);

        result.Status.Should().Be(TrashMoveStatus.Moved);
        File.Exists(_media.Combine("Band/Album/01 Song.mp3")).Should().BeFalse();
        File.Exists(_media.Combine("Band/Album/cover.jpg")).Should().BeFalse();
        string move = Directory.GetDirectories(_media.Combine(TrashFolder.Name)).Should().ContainSingle().Subject;
        Path.GetFileName(move).Should().MatchRegex("^20261216T101500Z-[0-9a-f]{8}$");
        File.ReadAllBytes(Path.Combine(move, "Band", "Album", "01 Song.mp3")).Should().Equal(1, 2, 3);
        File.ReadAllBytes(Path.Combine(move, "Band", "Album", "cover.jpg")).Should().Equal(4, 5);
        _repository.Files.Should().BeEquivalentTo(result.Files);
        _repository.Files.Select(file => (file.SourceId, file.OriginalPath, file.Size, file.Reason, file.TrashedAt))
            .Should().BeEquivalentTo([
                (_source.Id, "Band/Album/01 Song.mp3", 3L, TrashReason.Deleted, _now),
                (_source.Id, "Band/Album/cover.jpg", 2L, TrashReason.Deleted, _now),
            ]);
        _repository.Files.Should().AllSatisfy(file =>
            file.TrashPath.Should().Be(Path.GetFileName(move) + "/" + file.OriginalPath));
    }

    [Test]
    public async Task MoveAsync_SamePathTwice_KeepsBothVersions()
    {
        await _trash.MoveAsync(_source.Id, ["Band/Album/cover.jpg"], TrashReason.Replaced);
        File.WriteAllBytes(_media.Combine("Band/Album/cover.jpg"), [6]);

        TrashMoveResult second = await _trash.MoveAsync(_source.Id, ["Band/Album/cover.jpg"], TrashReason.Replaced);

        second.IsMoved.Should().BeTrue();
        _repository.Files.Select(file => file.TrashPath).Should().OnlyHaveUniqueItems().And.HaveCount(2);
        Directory.GetDirectories(_media.Combine(TrashFolder.Name)).Should().HaveCount(2);
    }

    [Test]
    public async Task MoveAsync_OneFileMissing_PutsTheOthersBack()
    {
        TrashMoveResult result = await _trash.MoveAsync(
            _source.Id,
            ["Band/Album/cover.jpg", "Band/Album/02 Gone.mp3"],
            TrashReason.Deleted);

        result.Status.Should().Be(TrashMoveStatus.FileMissing);
        File.ReadAllBytes(_media.Combine("Band/Album/cover.jpg")).Should().Equal(4, 5);
        _repository.Files.Should().BeEmpty();
        Directory.Exists(_media.Combine(TrashFolder.Name)).Should().BeFalse();
    }

    [Test]
    public async Task MoveAsync_EntriesCannotBeSaved_PutsTheFilesBack()
    {
        _repository.FailToAdd = true;

        TrashMoveResult result = await _trash.MoveAsync(
            _source.Id,
            ["Band/Album/01 Song.mp3", "Band/Album/cover.jpg"],
            TrashReason.Deleted);

        result.Status.Should().Be(TrashMoveStatus.Failed);
        File.ReadAllBytes(_media.Combine("Band/Album/01 Song.mp3")).Should().Equal(1, 2, 3);
        File.ReadAllBytes(_media.Combine("Band/Album/cover.jpg")).Should().Equal(4, 5);
        Directory.Exists(_media.Combine(TrashFolder.Name)).Should().BeFalse();
    }

    [Test]
    public async Task MoveAsync_UnknownSourceOrMissingFolder_MovesNothing()
    {
        TrashMoveResult unknown = await _trash.MoveAsync(Guid.NewGuid(), ["Band/Album/cover.jpg"], TrashReason.Deleted);
        MediaSourceInfo gone = _sources.Add(_media.Combine("Unmounted"));
        TrashMoveResult missing = await _trash.MoveAsync(gone.Id, ["cover.jpg"], TrashReason.Deleted);

        unknown.Status.Should().Be(TrashMoveStatus.SourceUnavailable);
        missing.Status.Should().Be(TrashMoveStatus.SourceUnavailable);
        File.Exists(_media.Combine("Band/Album/cover.jpg")).Should().BeTrue();
    }

    [TestCase("../outside.mp3")]
    [TestCase("Band/../../outside.mp3")]
    [TestCase("/etc/passwd")]
    [TestCase(".wavemp-trash/move/Song.mp3")]
    [TestCase("Band//Song.mp3")]
    public async Task MoveAsync_UnsafePath_MovesNothing(string path)
    {
        TrashMoveResult result = await _trash.MoveAsync(
            _source.Id,
            ["Band/Album/cover.jpg", path],
            TrashReason.Deleted);

        result.Status.Should().Be(TrashMoveStatus.Failed);
        File.Exists(_media.Combine("Band/Album/cover.jpg")).Should().BeTrue();
        _repository.Files.Should().BeEmpty();
    }

    [Test]
    public async Task MoveAsync_NoFiles_DoesNothing()
    {
        TrashMoveResult result = await _trash.MoveAsync(_source.Id, [], TrashReason.Deleted);

        result.Should().BeEquivalentTo(new TrashMoveResult(TrashMoveStatus.Moved, []));
        Directory.Exists(_media.Combine(TrashFolder.Name)).Should().BeFalse();
    }

    [Test]
    public async Task PutBackAsync_MovedFiles_AreBackWithoutEntriesUnlessTheirPlaceIsTaken()
    {
        TrashMoveResult moved = await _trash.MoveAsync(
            _source.Id,
            ["Band/Album/01 Song.mp3", "Band/Album/cover.jpg"],
            TrashReason.Replaced);
        File.WriteAllBytes(_media.Combine("Band/Album/cover.jpg"), [9]);

        int count = await _trash.PutBackAsync(moved.Files);

        count.Should().Be(1);
        File.ReadAllBytes(_media.Combine("Band/Album/01 Song.mp3")).Should().Equal(1, 2, 3);
        File.ReadAllBytes(_media.Combine("Band/Album/cover.jpg")).Should().Equal(9);
        _repository.Files.Should().ContainSingle().Which.OriginalPath.Should().Be("Band/Album/cover.jpg");
    }
}
