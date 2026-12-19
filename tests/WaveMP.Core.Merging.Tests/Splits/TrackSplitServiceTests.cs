using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using WaveMP.Core.Merging.Splits;
using WaveMP.Core.Merging.Tests.Fakes;
using WaveMP.Core.Scanning.Options;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Scanning.Writers;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Files;

namespace WaveMP.Core.Merging.Tests.Splits;

/// <summary>
/// Splitting a song on disk: the chosen files are renamed to a free base name, never copied, and become a new song;
/// a step that fails gives the files their names back.
/// </summary>
[TestFixture]
public class TrackSplitServiceTests
{
    private TemporaryDirectory _folder = null!;
    private ITrackMergeRepository _repository = null!;
    private ILibraryScanner _scanner = null!;
    private FakeFileMover _mover = null!;
    private TrackSplitService _service = null!;
    private TrackMergeSong _song = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = new TemporaryDirectory();
        _repository = Substitute.For<ITrackMergeRepository>();
        _scanner = Substitute.For<ILibraryScanner>();
        _mover = new FakeFileMover();
        FakeSourceCatalog sources = new();
        sources.Add(Songs.SourceId, _folder.Path);
        _service = new TrackSplitService(
            _repository,
            sources,
            _mover,
            _scanner,
            new LibraryWriteLock(),
            Options.Create(new ScanOptions()),
            TimeProvider.System,
            NullLogger<TrackSplitService>.Instance);
        _song = Songs.Song(
            "Album",
            "Song",
            [
                Songs.File("Album/Song.flac", MediaFileKind.Audio),
                Songs.File("Album/Song.mp3", MediaFileKind.Audio),
                Songs.File("Album/Song.mkv", MediaFileKind.Video),
                Songs.File("Album/Song.jpg", MediaFileKind.Image),
            ]);
        foreach (TrackMergeFile file in _song.Files)
        {
            Write(file.RelativePath);
        }

        _repository.GetSongsAsync(Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<IReadOnlyList<Guid>>().Contains(_song.TrackId) ? [_song] : []);
    }

    [TearDown]
    public void TearDown()
    {
        _folder.Dispose();
    }

    [Test]
    public async Task SplitAsync_Video_RenamesItToTheProposedNameAndSavesTheNewSong()
    {
        TrackSplitResult result = await _service.SplitAsync(
            new TrackSplitRequest(_song.TrackId, [_song.FileOf("Song.mkv").Id]));

        result.Status.Should().Be(TrackSplitStatus.Done);
        result.Preview!.NewTrackId.Should().NotBeNull();
        Files().Should().BeEquivalentTo(
            "Album/Song.flac",
            "Album/Song.mp3",
            "Album/Song.jpg",
            "Album/Song (Video).mkv");
        await _repository.Received(1).SplitAsync(
            Arg.Is<TrackSplitChanges>(changes =>
                changes.TrackId == _song.TrackId
                && changes.NewTrackId == result.Preview.NewTrackId
                && changes.BaseName == "Song (Video)"
                && changes.Renames.Single().RelativePath == "Album/Song (Video).mkv"),
            Arg.Any<CancellationToken>());
        await _scanner.Received(1).RefreshFoldersAsync(
            Arg.Is<IReadOnlyCollection<FolderRefresh>>(folders => folders.Single().DirectoryPath == "Album"),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SplitAsync_OneOfSeveralAudioFilesWithAName_RenamesOnlyIt()
    {
        TrackSplitResult result = await _service.SplitAsync(
            new TrackSplitRequest(_song.TrackId, [_song.FileOf("Song.mp3").Id], "  Song (Radio Edit) "));

        result.Preview!.BaseName.Should().Be("Song (Radio Edit)");
        Files().Should().Contain("Album/Song (Radio Edit).mp3").And.NotContain("Album/Song.mp3");
    }

    [Test]
    public async Task PreviewAsync_ProposedNameOnDisk_ProposesTheNextOneAndChangesNothing()
    {
        Write("Album/Song (Video).txt");

        TrackSplitResult result = await _service.PreviewAsync(
            new TrackSplitRequest(_song.TrackId, [_song.FileOf("Song.mkv").Id]));

        (result.Preview!.BaseName, result.Preview.ProposedBaseName).Should().Be(("Song (Video 2)", "Song (Video 2)"));
        Files().Should().Contain("Album/Song.mkv");
        await _repository.DidNotReceiveWithAnyArgs().SplitAsync(default!, default);
    }

    [Test]
    public async Task SplitAsync_NameOfAnotherSong_ReturnsNameTaken()
    {
        _repository.IsBaseNameTakenAsync(Songs.SourceId, "Album", "Other", Arg.Any<CancellationToken>()).Returns(true);

        TrackSplitResult result = await _service.SplitAsync(
            new TrackSplitRequest(_song.TrackId, [_song.FileOf("Song.mkv").Id], "Other"));

        result.Status.Should().Be(TrackSplitStatus.NameTaken);
        Files().Should().Contain("Album/Song.mkv");
    }

    [Test]
    public async Task SplitAsync_SecondMoveFails_GivesTheFirstFileItsNameBack()
    {
        _mover.FailFor = "Song.mkv";

        TrackSplitResult result = await _service.SplitAsync(
            new TrackSplitRequest(_song.TrackId, [_song.FileOf("Song.jpg").Id, _song.FileOf("Song.mkv").Id]));

        result.Status.Should().Be(TrackSplitStatus.NotMovable);
        Files().Should().BeEquivalentTo("Album/Song.flac", "Album/Song.mp3", "Album/Song.jpg", "Album/Song.mkv");
        await _repository.DidNotReceiveWithAnyArgs().SplitAsync(default!, default);
    }

    [Test]
    public async Task SplitAsync_NoFiles_NeedsMedia()
    {
        (await _service.SplitAsync(new TrackSplitRequest(_song.TrackId, [])))
            .Status.Should().Be(TrackSplitStatus.NeedsMedia);
    }

    [Test]
    public async Task SplitAsync_UnknownSong_ReturnsTrackNotFound()
    {
        (await _service.SplitAsync(new TrackSplitRequest(Guid.NewGuid(), [])))
            .Status.Should().Be(TrackSplitStatus.TrackNotFound);
    }

    private void Write(string relativePath)
    {
        string path = _folder.Combine(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, relativePath);
    }

    private IEnumerable<string> Files()
    {
        return Directory.EnumerateFiles(_folder.Path, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(_folder.Path, path).Replace('\\', '/'));
    }
}
