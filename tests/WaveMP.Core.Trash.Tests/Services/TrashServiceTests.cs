using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Metadata.Sources;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Trash.Files;
using WaveMP.Core.Trash.Services;
using WaveMP.Core.Trash.Tests.Fakes;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Files;

namespace WaveMP.Core.Trash.Tests.Services;

/// <summary>
/// The trash of a media folder of the test: restore, delete for good, empty, and the clean-up with the expiry.
/// </summary>
[TestFixture]
public class TrashServiceTests
{
    private static readonly DateTimeOffset _start = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private TemporaryDirectory _media = null!;
    private FakeSourceCatalog _sources = null!;
    private MediaSourceInfo _source = null!;
    private InMemoryTrashedFileRepository _repository = null!;
    private FakeSnapshot<TrashSettings> _settings = null!;
    private TimeProvider _clock = null!;
    private DateTimeOffset _now;
    private MediaFileTrash _trash = null!;
    private TrashService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _media = new TemporaryDirectory();
        _sources = new FakeSourceCatalog();
        _source = _sources.Add(_media.Path);
        _repository = new InMemoryTrashedFileRepository();
        _settings = new FakeSnapshot<TrashSettings>(new TrashSettings());
        _now = _start;
        _clock = Substitute.For<TimeProvider>();
        _clock.GetUtcNow().Returns(_ => _now);
        TrashLock trashLock = new();
        _trash = new MediaFileTrash(_sources, _repository, trashLock, _clock, NullLogger<MediaFileTrash>.Instance);
        _service = new TrashService(
            _repository,
            _sources,
            _settings,
            trashLock,
            _clock,
            NullLogger<TrashService>.Instance);
        _media.CreateDirectory("Band/Album");
    }

    [TearDown]
    public void TearDown()
    {
        _media.Dispose();
    }

    [Test]
    public async Task RestoreAsync_FileInTheTrash_PutsItBackAtItsOriginalPath()
    {
        TrashedFile file = await TrashAsync("Band/Album/01 Song.mp3", [1, 2, 3]);
        Directory.Delete(_media.Combine("Band"), recursive: true);

        TrashRestoreStatus status = await _service.RestoreAsync(file.Id);

        status.Should().Be(TrashRestoreStatus.Restored);
        File.ReadAllBytes(_media.Combine("Band/Album/01 Song.mp3")).Should().Equal(1, 2, 3);
        _repository.Files.Should().BeEmpty();
        Directory.Exists(_media.Combine(TrashFolder.Name)).Should().BeFalse("the empty trash folder is removed");
    }

    [Test]
    public async Task RestoreAsync_AnotherFileAtTheOriginalPath_ReplacesNothing()
    {
        TrashedFile file = await TrashAsync("Band/Album/cover.jpg", [1]);
        File.WriteAllBytes(_media.Combine("Band/Album/cover.jpg"), [2]);

        TrashRestoreStatus status = await _service.RestoreAsync(file.Id);

        status.Should().Be(TrashRestoreStatus.TargetExists);
        File.ReadAllBytes(_media.Combine("Band/Album/cover.jpg")).Should().Equal(2);
        File.ReadAllBytes(TrashFullPath(file)).Should().Equal(1);
        _repository.Files.Should().ContainSingle();
    }

    [Test]
    public async Task RestoreAsync_UnknownIdMissingFileOrMissingSource_ChangesNothing()
    {
        TrashedFile gone = await TrashAsync("Band/Album/gone.mp3", [1]);
        File.Delete(TrashFullPath(gone));
        MediaSourceInfo unmounted = _sources.Add(_media.Combine("Unmounted"));
        TrashedFile elsewhere = Entry(unmounted.Id, "Song.mp3");
        await _repository.AddAsync([elsewhere]);

        (await _service.RestoreAsync(Guid.NewGuid())).Should().Be(TrashRestoreStatus.NotFound);
        (await _service.RestoreAsync(gone.Id)).Should().Be(TrashRestoreStatus.FileMissing);
        (await _service.RestoreAsync(elsewhere.Id)).Should().Be(TrashRestoreStatus.SourceUnavailable);
        _repository.Files.Should().HaveCount(2);
    }

    [Test]
    public async Task DeleteAsync_FileInTheTrash_DeletesItForGood()
    {
        TrashedFile file = await TrashAsync("Band/Album/cover.jpg", [1]);

        TrashDeleteStatus status = await _service.DeleteAsync(file.Id);

        status.Should().Be(TrashDeleteStatus.Deleted);
        File.Exists(TrashFullPath(file)).Should().BeFalse();
        File.Exists(_media.Combine("Band/Album/cover.jpg")).Should().BeFalse();
        _repository.Files.Should().BeEmpty();
        Directory.Exists(_media.Combine(TrashFolder.Name)).Should().BeFalse();
    }

    [Test]
    public async Task DeleteAsync_FileAlreadyGoneOrUnknownId_RemovesTheEntryOrFindsNothing()
    {
        TrashedFile file = await TrashAsync("Band/Album/cover.jpg", [1]);
        File.Delete(TrashFullPath(file));

        (await _service.DeleteAsync(file.Id)).Should().Be(TrashDeleteStatus.Deleted);
        (await _service.DeleteAsync(file.Id)).Should().Be(TrashDeleteStatus.NotFound);
        _repository.Files.Should().BeEmpty();
    }

    [Test]
    public async Task EmptyAsync_SeveralFiles_DeletesThoseItCanReach()
    {
        TrashedFile first = await TrashAsync("Band/Album/01 Song.mp3", [1]);
        TrashedFile second = await TrashAsync("Band/Album/cover.jpg", [2]);
        MediaSourceInfo unmounted = _sources.Add(_media.Combine("Unmounted"));
        TrashedFile elsewhere = Entry(unmounted.Id, "Song.mp3");
        await _repository.AddAsync([elsewhere]);

        TrashEmptyResult result = await _service.EmptyAsync();

        result.Should().Be(new TrashEmptyResult(DeletedCount: 2, FailedCount: 1));
        File.Exists(TrashFullPath(first)).Should().BeFalse();
        File.Exists(TrashFullPath(second)).Should().BeFalse();
        _repository.Files.Should().ContainSingle().Which.Id.Should().Be(elsewhere.Id);
        Directory.Exists(_media.Combine(TrashFolder.Name)).Should().BeFalse();
    }

    [Test]
    public async Task CleanUpAsync_TimeRanOut_DeletesOnlyTheExpiredFiles()
    {
        TrashedFile old = await TrashAsync("Band/Album/old.mp3", [1]);
        _now = _start.AddDays(20);
        TrashedFile recent = await TrashAsync("Band/Album/recent.mp3", [2]);
        _now = _start.AddDays(30);

        TrashCleanupResult result = await _service.CleanUpAsync();

        result.Should().Be(new TrashCleanupResult(DeletedCount: 1, RecordedCount: 0, DroppedCount: 0, FailedCount: 0));
        File.Exists(TrashFullPath(old)).Should().BeFalse();
        File.ReadAllBytes(TrashFullPath(recent)).Should().Equal(2);
        _repository.Files.Should().ContainSingle().Which.Id.Should().Be(recent.Id);
    }

    [Test]
    public async Task CleanUpAsync_ShorterRetention_AppliesWithTheNextCleanUp()
    {
        TrashedFile file = await TrashAsync("Band/Album/cover.jpg", [1]);
        _now = _start.AddDays(2);

        (await _service.CleanUpAsync()).DeletedCount.Should().Be(0);
        _settings.Current = new TrashSettings { RetentionDays = 1 };
        (await _service.CleanUpAsync()).DeletedCount.Should().Be(1);

        File.Exists(TrashFullPath(file)).Should().BeFalse();
        Directory.Exists(_media.Combine(TrashFolder.Name)).Should().BeFalse();
    }

    [Test]
    public async Task CleanUpAsync_FilesWithoutEntry_AreRecordedWithTheTimeOfTheirMove()
    {
        WriteTrashFile("20261125T080000Z-0123abcd/Band/Album/old.mp3", [1]);
        WriteTrashFile("20261130T120000Z-89abcdef/Band/Album/cover.jpg", [2, 3]);
        WriteTrashFile("Dropped by hand.mp3", [4]);
        WriteTrashFile("20261130T120000Z-89abcdef/Band/.DS_Store", [5]);

        TrashCleanupResult result = await _service.CleanUpAsync();

        result.Should().Be(new TrashCleanupResult(DeletedCount: 0, RecordedCount: 3, DroppedCount: 0, FailedCount: 0));
        _repository.Files.Select(file => (file.OriginalPath, file.TrashPath, file.Size, file.Reason, file.TrashedAt))
            .Should().BeEquivalentTo([
                ("Band/Album/old.mp3", "20261125T080000Z-0123abcd/Band/Album/old.mp3", 1L, TrashReason.Unknown,
                    new DateTimeOffset(2026, 11, 25, 8, 0, 0, TimeSpan.Zero)),
                ("Band/Album/cover.jpg", "20261130T120000Z-89abcdef/Band/Album/cover.jpg", 2L, TrashReason.Unknown,
                    new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero)),
                ("Dropped by hand.mp3", "Dropped by hand.mp3", 1L, TrashReason.Unknown, _start),
            ]);
        (await _service.CleanUpAsync()).RecordedCount.Should().Be(0, "every file has an entry now");
    }

    [Test]
    public async Task CleanUpAsync_RecordedFileWhoseTimeRanOut_IsDeletedAtOnce()
    {
        WriteTrashFile("20261001T080000Z-0123abcd/Band/old.mp3", [1]);

        TrashCleanupResult result = await _service.CleanUpAsync();

        result.Should().Be(new TrashCleanupResult(DeletedCount: 1, RecordedCount: 1, DroppedCount: 0, FailedCount: 0));
        _repository.Files.Should().BeEmpty();
        Directory.Exists(_media.Combine(TrashFolder.Name)).Should().BeFalse();
    }

    [Test]
    public async Task CleanUpAsync_EntriesWithoutFileOrSource_AreDroppedButAnUnmountedSourceIsLeftAlone()
    {
        TrashedFile gone = await TrashAsync("Band/Album/gone.mp3", [1]);
        File.Delete(TrashFullPath(gone));
        TrashedFile ofRemovedSource = Entry(Guid.NewGuid(), "Song.mp3");
        MediaSourceInfo unmounted = _sources.Add(_media.Combine("Unmounted"));
        TrashedFile ofUnmountedSource = Entry(unmounted.Id, "Song.mp3");
        ofUnmountedSource.TrashedAt = _start.AddDays(-100);
        await _repository.AddAsync([ofRemovedSource, ofUnmountedSource]);

        TrashCleanupResult result = await _service.CleanUpAsync();

        result.Should().Be(new TrashCleanupResult(DeletedCount: 0, RecordedCount: 0, DroppedCount: 2, FailedCount: 0));
        _repository.Files.Should().ContainSingle().Which.Id.Should().Be(ofUnmountedSource.Id);
    }

    [Test]
    public async Task ListAsync_Files_NewestFirstWithTheirSourceAndExpiry()
    {
        TrashedFile older = await TrashAsync("Band/Album/a.mp3", [1]);
        _now = _start.AddHours(1);
        TrashedFile newer = await TrashAsync("Band/Album/b.mp3", [2, 2]);
        _settings.Current = new TrashSettings { RetentionDays = 7 };

        Page<TrashedFileItem> page = await _service.ListAsync(new TrashListRequest(0, 10));
        Page<TrashedFileItem> bySize = await _service.ListAsync(
            new TrashListRequest(0, 10, TrashedFileSortField.Size));

        page.Total.Should().Be(2);
        page.Items.Select(item => item.File.Id).Should().Equal(newer.Id, older.Id);
        page.Items[0].SourceName.Should().Be("Music");
        page.Items[0].ExpiresAt.Should().Be(_start.AddHours(1).AddDays(7));
        bySize.Items.Select(item => item.File.Id).Should().Equal(older.Id, newer.Id);
    }

    [Test]
    public async Task SummarizeAsync_Files_CountsThemWithTheirSizeAndTheRetention()
    {
        await TrashAsync("Band/Album/a.mp3", [1, 2]);
        await TrashAsync("Band/Album/b.mp3", [3, 4, 5]);

        TrashSummary summary = await _service.SummarizeAsync();

        summary.Should().Be(new TrashSummary(2, 5, 30));
    }

    private async Task<TrashedFile> TrashAsync(string path, byte[] content)
    {
        string fullPath = _media.Combine(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllBytes(fullPath, content);
        TrashMoveResult result = await _trash.MoveAsync(_source.Id, [path], TrashReason.Deleted);
        result.IsMoved.Should().BeTrue();
        return result.Files.Single();
    }

    private TrashedFile Entry(Guid sourceId, string path)
    {
        return new TrashedFile
        {
            Id = Guid.NewGuid(),
            SourceId = sourceId,
            OriginalPath = path,
            TrashPath = "20261201T080000Z-0123abcd/" + path,
            Size = 1,
            Reason = TrashReason.Deleted,
            TrashedAt = _now,
        };
    }

    private void WriteTrashFile(string trashPath, byte[] content)
    {
        string fullPath = _media.Combine(TrashFolder.Name + "/" + trashPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllBytes(fullPath, content);
    }

    private string TrashFullPath(TrashedFile file)
    {
        return _media.Combine(TrashFolder.Name + "/" + file.TrashPath);
    }
}
