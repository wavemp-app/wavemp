using AwesomeAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using WaveMP.Core.Imports.Tests.Databases;
using WaveMP.Core.OnlineMetadata.Matches;
using WaveMP.Core.OnlineMetadata.Searches;
using WaveMP.Core.Organizing.Files;
using WaveMP.Data;
using WaveMP.Data.Entities;
using WaveMP.Testing.Media;

namespace WaveMP.Core.Imports.Tests.Pipelines;

/// <summary>
/// The import pipeline with synthetic media: files are checked, placed with the layout template, moved into the media
/// folder and added to the library, or rejected with a stable code.
/// </summary>
[TestFixture]
public class ImportPipelineTests : ImportDatabaseTestBase
{
    private static readonly TestTags _songTags = new()
    {
        Title = "Song",
        Artist = "Band",
        AlbumArtist = "Band",
        Album = "Album",
        Track = "3",
    };

    private static readonly OnlineTrackValues _values = new("Song", "Band", "Album", "Band", 2001, 3, 1, null);

    protected override string DatabaseName => "wavemp_tests_imports_pipeline";

    [Test]
    public async Task ProcessAsync_TaggedAudio_MovesItWithTheLayoutTemplateIntoTheLibrary()
    {
        ImportItem item = await StageAudioAsync("upload.flac", _songTags, AudioFormat.Flac);
        string stagedPath = Staging.PathOf(item);

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Imported);
        done.ErrorCode.Should().BeNull();
        done.Stage.Should().BeNull();
        done.CompletedAt.Should().Be(Now);
        done.SourceId.Should().Be(MediaSource.DefaultId);
        done.TargetPath.Should().Be("Band/Album/03 Song.flac");
        File.Exists(Media.Combine("Band/Album/03 Song.flac")).Should().BeTrue();
        File.Exists(stagedPath).Should().BeFalse();
        Track track = (await TrackAsync(done.TrackId))!;
        track.Title.Should().Be("Song");
        track.ReviewedAt.Should().BeNull("new songs start unreviewed, so they are listed in the review");
        done.DuplicateTrackId.Should().BeNull();
        done.LookupStatus.Should().Be(ImportLookupStatus.Skipped);
    }

    [Test]
    public async Task ProcessAsync_Video_IsImportedLikeAudio()
    {
        ImportItem item = await StageAsync(
            "clip.mkv",
            path => TestMediaGenerator.CreateVideoAsync(path, VideoFormat.Mkv, 64, 48, _songTags),
            MediaFileKind.Video);

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Imported);
        done.TargetPath.Should().Be("Band/Album/03 Song.mkv");
        (await TrackAsync(done.TrackId))!.HasVideo.Should().BeTrue();
    }

    [Test]
    public async Task ProcessAsync_NoTags_KeepsTheNameOfTheUploadedFile()
    {
        ImportItem item = await StageAudioAsync("Artist - Title.mp3", tags: null);

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Imported);
        done.TargetPath.Should().Be("Artist - Title.mp3");
        File.Exists(Media.Combine("Artist - Title.mp3")).Should().BeTrue();
    }

    [Test]
    public async Task ProcessAsync_EveryStep_IsSavedAndToldBeforeItHappens()
    {
        List<(ImportStatus Status, ImportStage? Stage)> told = [];
        await Notifier.ImportChangedAsync(
            Arg.Do<ImportItem>(changed => told.Add((changed.Status, changed.Stage))),
            Arg.Any<CancellationToken>());
        ImportItem item = await StageAudioAsync("upload.mp3", _songTags);

        await ProcessAsync(item);

        told.Select(change => change.Stage).Should().Equal(
            ImportStage.Checking,
            ImportStage.ReadingTags,
            ImportStage.DetectingDuplicates,
            ImportStage.Moving,
            ImportStage.AddingToLibrary,
            ImportStage.LookingUpMetadata,
            null);
        told.Select(change => change.Status).Should().Equal(
            [.. Enumerable.Repeat(ImportStatus.Processing, 6), ImportStatus.Imported]);
    }

    // Fixed bytes; named .flac, ffprobe reports a FLAC stream for them, of which nothing can be decoded.
    [TestCase("broken.mp3", MediaFileKind.Audio)]
    [TestCase("broken.flac", MediaFileKind.Audio)]
    [TestCase("broken.m4a", MediaFileKind.Audio)]
    [TestCase("broken.ogg", MediaFileKind.Audio)]
    [TestCase("broken.mkv", MediaFileKind.Video)]
    [TestCase("broken.mp4", MediaFileKind.Video)]
    public async Task ProcessAsync_BrokenFile_RejectsItAsUnreadableAndDeletesIt(string name, MediaFileKind kind)
    {
        ImportItem item = await StageAsync(
            name,
            path =>
            {
                TestMediaGenerator.CreateCorruptFile(path);
                return Task.CompletedTask;
            },
            kind);

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Rejected);
        done.ErrorCode.Should().Be(ImportErrorCode.Unreadable);
        done.Stage.Should().Be(ImportStage.Checking);
        File.Exists(Staging.PathOf(item)).Should().BeFalse();
        Directory.EnumerateFileSystemEntries(Media.Path).Should().BeEmpty();
    }

    [Test]
    public async Task ProcessAsync_FlacWithAValidHeaderButNoAudio_RejectsItAsUnreadable()
    {
        ImportItem item = await StageAsync("header.flac", path =>
        {
            TestMediaGenerator.CreateFlacWithoutAudio(path);
            return Task.CompletedTask;
        });

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Rejected);
        done.ErrorCode.Should().Be(ImportErrorCode.Unreadable);
        Directory.EnumerateFileSystemEntries(Media.Path).Should().BeEmpty();
    }

    [Test]
    public async Task ProcessAsync_ProtectedFile_RejectsItAsProtected()
    {
        ImportItem item = await StageAsync(
            "bought.m4a",
            path => TestMediaGenerator.CreateProtectedAudioAsync(path, _songTags));

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Rejected);
        done.ErrorCode.Should().Be(ImportErrorCode.Protected);
        Directory.EnumerateFileSystemEntries(Media.Path).Should().BeEmpty();
    }

    [Test]
    public async Task ProcessAsync_ExtensionTheLibraryDoesNotUse_RejectsItAsUnsupported()
    {
        ImportItem item = await StageAsync("notes.txt", path => File.WriteAllTextAsync(path, "text"));

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Rejected);
        done.ErrorCode.Should().Be(ImportErrorCode.UnsupportedFormat);
    }

    [Test]
    public async Task ProcessAsync_FileShorterThanAnnounced_FailsAsIncomplete()
    {
        ImportItem item = await StageAsync(
            "upload.mp3",
            path => TestMediaGenerator.CreateAudioAsync(path, AudioFormat.Mp3, _songTags),
            size: 10_000_000);

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Failed);
        done.ErrorCode.Should().Be(ImportErrorCode.Incomplete);
    }

    [Test]
    public async Task ProcessAsync_StagedFileGone_FailsAsMissing()
    {
        ImportItem item = await StageAudioAsync("upload.mp3", _songTags);
        File.Delete(Staging.PathOf(item));

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Failed);
        done.ErrorCode.Should().Be(ImportErrorCode.FileMissing);
    }

    [Test]
    public async Task ProcessAsync_ReadOnlyMediaFolder_FailsAndChangesNothing()
    {
        WriteProbe.Probe(Arg.Any<string>()).Returns(MediaFolderState.ReadOnly);
        ImportItem item = await StageAudioAsync("upload.mp3", _songTags);

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Failed);
        done.ErrorCode.Should().Be(ImportErrorCode.MediaSourceNotWritable);
        Directory.EnumerateFileSystemEntries(Media.Path).Should().BeEmpty();
    }

    [Test]
    public async Task ProcessAsync_FileAtThePlaceAlready_RejectsItAndKeepsTheOtherFile()
    {
        await TestMediaGenerator.CreateAudioAsync(
            Media.Combine("Band/Album/03 Song.mp3"),
            AudioFormat.Mp3,
            _songTags,
            durationSeconds: 2);
        byte[] existing = await File.ReadAllBytesAsync(Media.Combine("Band/Album/03 Song.mp3"));
        ImportItem item = await StageAudioAsync("upload.mp3", _songTags);

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Rejected);
        done.ErrorCode.Should().Be(ImportErrorCode.AlreadyExists);
        (await File.ReadAllBytesAsync(Media.Combine("Band/Album/03 Song.mp3"))).Should().Equal(existing);
        File.Exists(Staging.PathOf(item)).Should().BeFalse();
    }

    [Test]
    public async Task ProcessAsync_SameSongInAnotherFolder_NamesItAsPossibleDuplicate()
    {
        await TestMediaGenerator.CreateAudioAsync(
            Media.Combine("Old/Song.mp3"),
            AudioFormat.Mp3,
            new TestTags { Title = "Song", Artist = "Band" },
            durationSeconds: 2);
        await ScanAsync();
        ImportItem item = await StageAudioAsync("upload.flac", _songTags, AudioFormat.Flac, durationSeconds: 2);

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Imported);
        Track existing = (await TrackAsync(done.DuplicateTrackId))!;
        existing.DirectoryPath.Should().Be("Old");
        done.TrackId.Should().NotBe(existing.Id);
    }

    [Test]
    public async Task ProcessAsync_VideoOfASongWithAudio_JoinsTheSongWithoutDuplicate()
    {
        await TestMediaGenerator.CreateAudioAsync(
            Media.Combine("Band/Album/03 Song.mp3"),
            AudioFormat.Mp3,
            _songTags);
        await ScanAsync();
        Guid songId;
        await using (WaveMpDbContext dbContext = CreateDbContext())
        {
            songId = dbContext.Tracks.Single().Id;
        }

        ImportItem item = await StageAsync(
            "clip.mkv",
            path => TestMediaGenerator.CreateVideoAsync(path, VideoFormat.Mkv, 64, 48, _songTags),
            MediaFileKind.Video);

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Imported);
        done.TrackId.Should().Be(songId);
        done.DuplicateTrackId.Should().BeNull();
        (await TrackAsync(songId))!.HasVideo.Should().BeTrue();
    }

    [Test]
    public async Task ProcessAsync_InterruptedAfterTheMove_GoesOnWithoutMovingAgain()
    {
        ImportItem item = await StageAudioAsync("upload.mp3", _songTags);
        Directory.CreateDirectory(Media.Combine("Band/Album"));
        File.Move(Staging.PathOf(item), Media.Combine("Band/Album/03 Song.mp3"));
        item.Status = ImportStatus.Processing;
        item.Stage = ImportStage.Moving;
        item.SourceId = MediaSource.DefaultId;
        item.TargetPath = "Band/Album/03 Song.mp3";
        await UpdateAsync(item);

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Imported);
        (await TrackAsync(done.TrackId))!.Title.Should().Be("Song");
    }

    [Test]
    public async Task ProcessAsync_MatchOnline_KeepsTheBestMatch()
    {
        var recording = Guid.NewGuid();
        Search.SearchTrackAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(new TrackSearchResult(
            OnlineSearchStatus.Searched,
            null,
            [
                new TrackMatch(recording, null, 91, null, _values),
                new TrackMatch(Guid.NewGuid(), null, 40, null, _values),
            ]));
        ImportItem item = await StageAudioAsync("upload.mp3", _songTags);

        ImportItem done = await ProcessAsync(item);

        await Search.Received(1).SearchTrackAsync(done.TrackId!.Value, Arg.Any<CancellationToken>());
        done.LookupStatus.Should().Be(ImportLookupStatus.Matched);
        done.LookupScore.Should().Be(91);
        done.LookupRecordingId.Should().Be(recording);
    }

    [Test]
    public async Task ProcessAsync_NothingFoundOnline_RecordsNoMatch()
    {
        Search.SearchTrackAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new TrackSearchResult(OnlineSearchStatus.Searched, null, []));
        ImportItem item = await StageAudioAsync("upload.mp3", _songTags);

        ImportItem done = await ProcessAsync(item);

        done.LookupStatus.Should().Be(ImportLookupStatus.NoMatch);
        done.LookupScore.Should().BeNull();
    }

    [Test]
    public async Task ProcessAsync_OnlineSearchFails_ImportsTheFileAnyway()
    {
        Search.SearchTrackAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("offline"));
        ImportItem item = await StageAudioAsync("upload.mp3", _songTags);

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Imported);
        done.LookupStatus.Should().Be(ImportLookupStatus.Failed);
    }

    [Test]
    public async Task ProcessAsync_ImportThatEnded_ChangesNothing()
    {
        ImportItem item = await StageAudioAsync("upload.mp3", _songTags);
        item.Status = ImportStatus.Rejected;
        item.ErrorCode = ImportErrorCode.Unreadable;
        await UpdateAsync(item);

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Rejected);
        File.Exists(Staging.PathOf(item)).Should().BeTrue();
    }
}
