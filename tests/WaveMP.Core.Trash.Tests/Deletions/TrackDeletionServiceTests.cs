using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using WaveMP.Core.Metadata.Sources;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Scanning.Writers;
using WaveMP.Core.Trash.Deletions;
using WaveMP.Core.Trash.Files;
using WaveMP.Core.Trash.Tests.Fakes;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Files;

namespace WaveMP.Core.Trash.Tests.Deletions;

/// <summary>
/// Deletes a song of a media folder of the test, or single files of it: the files go into the trash, the song leaves
/// the library only as a whole, and the folder is read again afterwards. If anything fails, every file stays.
/// </summary>
[TestFixture]
public class TrackDeletionServiceTests
{
    private TemporaryDirectory _media = null!;
    private FakeSourceCatalog _sources = null!;
    private MediaSourceInfo _source = null!;
    private InMemoryTrashedFileRepository _trashed = null!;
    private ITrackDeletionRepository _repository = null!;
    private ILibraryScanner _scanner = null!;
    private LibraryWriteLock _writeLock = null!;
    private TrackDeletionTarget _target = null!;
    private TrackDeletionFile _flac = null!;
    private TrackDeletionFile _mp3 = null!;
    private TrackDeletionFile _cover = null!;

    [SetUp]
    public void SetUp()
    {
        _media = new TemporaryDirectory();
        _sources = new FakeSourceCatalog();
        _source = _sources.Add(_media.Path);
        _trashed = new InMemoryTrashedFileRepository();
        _repository = Substitute.For<ITrackDeletionRepository>();
        _scanner = Substitute.For<ILibraryScanner>();
        _writeLock = new LibraryWriteLock();
        _media.CreateDirectory("Band/Album");
        File.WriteAllBytes(_media.Combine("Band/Album/Song.flac"), [1, 2, 3]);
        File.WriteAllBytes(_media.Combine("Band/Album/Song.mp3"), [4, 5]);
        File.WriteAllBytes(_media.Combine("Band/Album/Song.jpg"), [6]);
        File.WriteAllBytes(_media.Combine("Band/Album/cover.jpg"), [7]);
        _flac = new TrackDeletionFile(Guid.NewGuid(), "Band/Album/Song.flac", MediaFileKind.Audio, 3);
        _mp3 = new TrackDeletionFile(Guid.NewGuid(), "Band/Album/Song.mp3", MediaFileKind.Audio, 2);
        _cover = new TrackDeletionFile(Guid.NewGuid(), "Band/Album/Song.jpg", MediaFileKind.Image, 1);
        _target = new TrackDeletionTarget(Guid.NewGuid(), _source.Id, "Band/Album", [_flac, _cover, _mp3], 4, 1, 2, 1);
        _repository.GetAsync(_target.TrackId, Arg.Any<CancellationToken>()).Returns(_target);
        _repository.DeleteTrackAsync(_target.TrackId, Arg.Any<CancellationToken>()).Returns(true);
    }

    [TearDown]
    public void TearDown()
    {
        _writeLock.Dispose();
        _media.Dispose();
    }

    [Test]
    public async Task PreviewAsync_WholeSong_ChangesNothing()
    {
        TrackDeletionResult result = await CreateService().PreviewAsync(_target.TrackId, null);

        result.Status.Should().Be(TrackDeletionStatus.Done);
        result.Preview!.DeletesSong.Should().BeTrue();
        result.Preview.Files.Should().Equal(_flac, _cover, _mp3);
        File.Exists(_media.Combine("Band/Album/Song.flac")).Should().BeTrue();
        _trashed.Files.Should().BeEmpty();
        await _repository.DidNotReceiveWithAnyArgs().DeleteTrackAsync(default, default);
    }

    [Test]
    public async Task DeleteAsync_WholeSong_MovesAllItsFilesIntoTheTrashAndRemovesTheSong()
    {
        TrackDeletionResult result = await CreateService().DeleteAsync(_target.TrackId, null);

        result.Status.Should().Be(TrackDeletionStatus.Done);
        result.Preview!.DeletesSong.Should().BeTrue();
        (result.Preview.TotalSize, result.Preview.Plays).Should().Be((6, 4));
        File.Exists(_media.Combine("Band/Album/Song.flac")).Should().BeFalse();
        File.Exists(_media.Combine("Band/Album/Song.mp3")).Should().BeFalse();
        File.Exists(_media.Combine("Band/Album/Song.jpg")).Should().BeFalse();
        File.Exists(_media.Combine("Band/Album/cover.jpg")).Should().BeTrue();
        _trashed.Files.Select(file => (file.OriginalPath, file.Reason)).Should().BeEquivalentTo([
            ("Band/Album/Song.flac", TrashReason.Deleted),
            ("Band/Album/Song.jpg", TrashReason.Deleted),
            ("Band/Album/Song.mp3", TrashReason.Deleted),
        ]);
        await _repository.Received(1).DeleteTrackAsync(_target.TrackId, Arg.Any<CancellationToken>());
        await _scanner.Received(1).RefreshFolderAsync(
            _source.Id,
            "Band/Album",
            Arg.Is<IReadOnlyCollection<string>>(changed => changed.Count == 0),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task DeleteAsync_OneAudioFile_MovesOnlyItAndKeepsTheSong()
    {
        TrackDeletionResult result = await CreateService().DeleteAsync(_target.TrackId, [_mp3.Id]);

        result.Status.Should().Be(TrackDeletionStatus.Done);
        (result.Preview!.DeletesSong, result.Preview.RemainingFiles).Should().Be((false, 2));
        File.Exists(_media.Combine("Band/Album/Song.mp3")).Should().BeFalse();
        File.Exists(_media.Combine("Band/Album/Song.flac")).Should().BeTrue();
        File.Exists(_media.Combine("Band/Album/Song.jpg")).Should().BeTrue();
        _trashed.Files.Should().ContainSingle().Which.OriginalPath.Should().Be("Band/Album/Song.mp3");
        await _repository.DidNotReceiveWithAnyArgs().DeleteTrackAsync(default, default);
        await _scanner.Received(1).RefreshFolderAsync(
            _source.Id,
            "Band/Album",
            Arg.Any<IReadOnlyCollection<string>>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task DeleteAsync_AFileGoneFromTheDisk_MovesTheOthersAndRemovesTheSong()
    {
        File.Delete(_media.Combine("Band/Album/Song.mp3"));

        TrackDeletionResult result = await CreateService().DeleteAsync(_target.TrackId, null);

        result.Status.Should().Be(TrackDeletionStatus.Done);
        _trashed.Files.Select(file => file.OriginalPath)
            .Should().BeEquivalentTo("Band/Album/Song.flac", "Band/Album/Song.jpg");
        await _repository.Received(1).DeleteTrackAsync(_target.TrackId, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task DeleteAsync_UnknownSong_ReturnsTrackNotFound()
    {
        TrackDeletionResult result = await CreateService().DeleteAsync(Guid.NewGuid(), null);

        result.Should().Be(TrackDeletionResult.Failure(TrackDeletionStatus.TrackNotFound));
        _trashed.Files.Should().BeEmpty();
    }

    [Test]
    public async Task DeleteAsync_AFileOfAnotherSong_ChangesNothing()
    {
        TrackDeletionResult result = await CreateService().DeleteAsync(_target.TrackId, [_mp3.Id, Guid.NewGuid()]);

        result.Status.Should().Be(TrackDeletionStatus.FileNotFound);
        File.Exists(_media.Combine("Band/Album/Song.mp3")).Should().BeTrue();
        _trashed.Files.Should().BeEmpty();
        await _scanner.DidNotReceiveWithAnyArgs().RefreshFolderAsync(default, default!, default!, default);
    }

    [Test]
    public async Task DeleteAsync_MediaFolderNotThere_ReturnsSourceUnavailable()
    {
        _sources.List.Clear();
        _sources.List.Add(_source with { RootPath = _media.Combine("Unmounted") });

        TrackDeletionResult result = await CreateService().DeleteAsync(_target.TrackId, null);

        result.Status.Should().Be(TrackDeletionStatus.SourceUnavailable);
        File.Exists(_media.Combine("Band/Album/Song.flac")).Should().BeTrue();
        await _repository.DidNotReceiveWithAnyArgs().DeleteTrackAsync(default, default);
    }

    [Test]
    public async Task DeleteAsync_FilesCannotBeMoved_KeepsTheSong()
    {
        IMediaFileTrash trash = Substitute.For<IMediaFileTrash>();
        trash.MoveAsync(default, default!, default, default)
            .ReturnsForAnyArgs(TrashMoveResult.Failure(TrashMoveStatus.Failed));

        TrackDeletionResult result = await CreateService(trash).DeleteAsync(_target.TrackId, null);

        result.Status.Should().Be(TrackDeletionStatus.Failed);
        await _repository.DidNotReceiveWithAnyArgs().DeleteTrackAsync(default, default);
        await _scanner.DidNotReceiveWithAnyArgs().RefreshFolderAsync(default, default!, default!, default);
    }

    [Test]
    public async Task DeleteAsync_SongCannotBeRemoved_PutsItsFilesBack()
    {
        _repository.DeleteTrackAsync(_target.TrackId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("The database is gone."));

        Func<Task> delete = () => CreateService().DeleteAsync(_target.TrackId, null);

        await delete.Should().ThrowAsync<InvalidOperationException>();
        File.ReadAllBytes(_media.Combine("Band/Album/Song.flac")).Should().Equal(1, 2, 3);
        File.ReadAllBytes(_media.Combine("Band/Album/Song.mp3")).Should().Equal(4, 5);
        File.ReadAllBytes(_media.Combine("Band/Album/Song.jpg")).Should().Equal(6);
        _trashed.Files.Should().BeEmpty();
    }

    [Test]
    public async Task DeleteAsync_FolderCannotBeReadAgain_StillDeletes()
    {
        _scanner.RefreshFolderAsync(default, default!, default!, default)
            .ThrowsAsyncForAnyArgs(new IOException("ffprobe is gone."));

        TrackDeletionResult result = await CreateService().DeleteAsync(_target.TrackId, null);

        result.Status.Should().Be(TrackDeletionStatus.Done);
        File.Exists(_media.Combine("Band/Album/Song.flac")).Should().BeFalse();
    }

    private TrackDeletionService CreateService(IMediaFileTrash? trash = null)
    {
        trash ??= new MediaFileTrash(
            _sources,
            _trashed,
            new TrashLock(),
            TimeProvider.System,
            NullLogger<MediaFileTrash>.Instance);
        return new TrackDeletionService(
            _repository,
            _sources,
            trash,
            _scanner,
            _writeLock,
            NullLogger<TrackDeletionService>.Instance);
    }
}
