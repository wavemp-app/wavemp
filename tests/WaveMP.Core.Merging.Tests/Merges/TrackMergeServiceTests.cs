using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using WaveMP.Core.Merging.Merges;
using WaveMP.Core.Merging.Tests.Fakes;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Scanning.Writers;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Files;

namespace WaveMP.Core.Merging.Tests.Merges;

/// <summary>
/// Merging songs on disk: the audio file and its companions get the name of the video, files the merged song does not
/// keep go into the trash, and a step that fails undoes the steps before.
/// </summary>
[TestFixture]
public class TrackMergeServiceTests
{
    private TemporaryDirectory _folder = null!;
    private ITrackMergeRepository _repository = null!;
    private ILibraryScanner _scanner = null!;
    private FolderTrash _trash = null!;
    private FakeFileMover _mover = null!;
    private TrackMergeService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = new TemporaryDirectory();
        _repository = Substitute.For<ITrackMergeRepository>();
        _scanner = Substitute.For<ILibraryScanner>();
        _trash = new FolderTrash(_folder.Path);
        _mover = new FakeFileMover();
        FakeSourceCatalog sources = new();
        sources.Add(Songs.SourceId, _folder.Path);
        _service = new TrackMergeService(
            _repository,
            sources,
            _trash,
            _mover,
            _scanner,
            new LibraryWriteLock(),
            NullLogger<TrackMergeService>.Instance);
    }

    [TearDown]
    public void TearDown()
    {
        _folder.Dispose();
    }

    [Test]
    public async Task MergeAsync_AudioAndVideo_RenamesTheAudioFileToTheVideoAndSavesTheMerge()
    {
        (TrackMergeSong audio, TrackMergeSong video) = AudioAndVideo();

        TrackMergeResult result = await _service.MergeAsync(new TrackMergeRequest([audio.TrackId, video.TrackId]));

        result.Status.Should().Be(TrackMergeStatus.Done);
        Files().Should().BeEquivalentTo("Videos/Clip.mkv", "Videos/Clip.mp3", "Videos/Clip.jpg");
        Directory.Exists(_folder.Combine("Album")).Should().BeFalse("the merge leaves the folder empty");
        await _repository.Received(1).MergeAsync(
            Arg.Is<TrackMergeChanges>(changes =>
                changes.TrackId == video.TrackId
                && changes.MergedTrackIds.SequenceEqual(new[] { audio.TrackId })
                && changes.Renames.Count == 2
                && changes.AudioTrackId == audio.TrackId
                && changes.VideoTrackId == video.TrackId
                && changes.TrashedFileIds.Count == 0),
            Arg.Any<CancellationToken>());
        await _scanner.Received(1).RefreshFoldersAsync(
            Arg.Is<IReadOnlyCollection<FolderRefresh>>(folders => folders.Count == 2),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task MergeAsync_DuplicatesOfTheSameKind_PutsTheWorseFileIntoTheTrash()
    {
        TrackMergeSong low = Song("Old", "Song", Songs.File("Old/Song.mp3", MediaFileKind.Audio, 128_000));
        TrackMergeSong high = Song("New", "Song", Songs.File("New/Song.flac", MediaFileKind.Audio, 900_000));
        Return(low, high);

        TrackMergeResult result = await _service.MergeAsync(new TrackMergeRequest([low.TrackId, high.TrackId]));

        result.Preview!.TrackId.Should().Be(high.TrackId);
        Files().Should().Equal("New/Song.flac");
        _trash.Files.Select(file => (file.OriginalPath, file.Reason)).Should().Equal(
            ("Old/Song.mp3", TrashReason.Merged));
        await _repository.Received(1).MergeAsync(
            Arg.Is<TrackMergeChanges>(changes => changes.TrashedFileIds.Single() == low.Files[0].Id),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task MergeAsync_MoveFails_UndoesTheMovesAndTheTrash()
    {
        (TrackMergeSong audio, TrackMergeSong video) = AudioAndVideo(
            Songs.File("Videos/Clip.webm", MediaFileKind.Video, 100_000));
        _mover.FailFor = "Song.mp3";

        TrackMergeResult result = await _service.MergeAsync(new TrackMergeRequest([audio.TrackId, video.TrackId]));

        result.Status.Should().Be(TrackMergeStatus.NotMovable);
        Files().Should().BeEquivalentTo("Album/Song.mp3", "Album/Song.jpg", "Videos/Clip.mkv", "Videos/Clip.webm");
        _trash.Files.Should().BeEmpty();
        await _repository.DidNotReceiveWithAnyArgs().MergeAsync(default!, default);
    }

    [Test]
    public async Task MergeAsync_DatabaseFails_PutsTheFilesBack()
    {
        (TrackMergeSong audio, TrackMergeSong video) = AudioAndVideo();
        _repository.MergeAsync(Arg.Any<TrackMergeChanges>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Database is gone"));

        Func<Task> merge = () => _service.MergeAsync(new TrackMergeRequest([audio.TrackId, video.TrackId]));

        await merge.Should().ThrowAsync<InvalidOperationException>();
        Files().Should().BeEquivalentTo("Album/Song.mp3", "Album/Song.jpg", "Videos/Clip.mkv");
    }

    [Test]
    public async Task PreviewAsync_FileOfAnotherSongHasTheName_ReturnsNameTakenAndChangesNothing()
    {
        (TrackMergeSong audio, TrackMergeSong video) = AudioAndVideo();
        Write("Videos/Clip.mp3");

        TrackMergeResult result = await _service.PreviewAsync(new TrackMergeRequest([audio.TrackId, video.TrackId]));

        result.Status.Should().Be(TrackMergeStatus.NameTaken);

        Files().Should().Contain("Album/Song.mp3");
    }

    [Test]
    public async Task MergeAsync_UnknownSong_ReturnsTrackNotFound()
    {
        (TrackMergeSong audio, _) = AudioAndVideo();

        (await _service.MergeAsync(new TrackMergeRequest([audio.TrackId, Guid.NewGuid()])))
            .Status.Should().Be(TrackMergeStatus.TrackNotFound);
    }

    private (TrackMergeSong Audio, TrackMergeSong Video) AudioAndVideo(
        params Func<Guid, TrackMergeFile>[] moreVideoFiles)
    {
        TrackMergeSong audio = Song(
            "Album",
            "Song",
            Songs.File("Album/Song.mp3", MediaFileKind.Audio, 320_000),
            Songs.File("Album/Song.jpg", MediaFileKind.Image));
        TrackMergeSong video = Song(
            "Videos",
            "Clip",
            [Songs.File("Videos/Clip.mkv", MediaFileKind.Video, 4_000_000), .. moreVideoFiles]);
        Return(audio, video);
        return (audio, video);
    }

    private TrackMergeSong Song(string directoryPath, string baseName, params Func<Guid, TrackMergeFile>[] files)
    {
        TrackMergeSong song = Songs.Song(directoryPath, baseName, files);
        foreach (TrackMergeFile file in song.Files)
        {
            Write(file.RelativePath);
        }

        return song;
    }

    private void Return(params TrackMergeSong[] songs)
    {
        _repository.GetSongsAsync(Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call => (IReadOnlyList<TrackMergeSong>)
            [
                .. call.Arg<IReadOnlyList<Guid>>()
                    .Select(id => songs.FirstOrDefault(song => song.TrackId == id))
                    .OfType<TrackMergeSong>(),
            ]);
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
            .Select(path => Path.GetRelativePath(_folder.Path, path).Replace('\\', '/'))
            .Where(path => !path.StartsWith(".wavemp-trash", StringComparison.Ordinal));
    }
}
