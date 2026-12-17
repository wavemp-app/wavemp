using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WaveMP.Core.Imports.Folders;
using WaveMP.Core.Imports.Services;
using WaveMP.Core.Imports.Tests.Databases;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Services;
using WaveMP.Data;
using WaveMP.Data.Entities;
using WaveMP.Testing.Media;

namespace WaveMP.Core.Imports.Tests.Pipelines;

/// <summary>
/// Files of the import folder in the import pipeline: imported files are moved out of the import folder, files that are
/// not imported go into its folder _failed with a text file that names the reason, and duplicates go to the review or
/// are skipped as the settings say.
/// </summary>
[TestFixture]
public class ImportFolderPipelineTests : ImportDatabaseTestBase
{
    private static readonly TestTags _songTags = new()
    {
        Title = "Song",
        Artist = "Band",
        AlbumArtist = "Band",
        Album = "Album",
        Track = "3",
    };

    protected override string DatabaseName => "wavemp_tests_imports_folder_pipeline";

    [Test]
    public async Task ProcessAsync_CompleteFile_MovesItOutOfTheImportFolderIntoTheLibrary()
    {
        ImportItem item = await DropAsync(
            "Drop/Album/upload.flac",
            path => TestMediaGenerator.CreateAudioAsync(path, AudioFormat.Flac, _songTags));

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Imported);
        done.TargetPath.Should().Be("Band/Album/03 Song.flac");
        done.FailedPath.Should().BeNull();
        File.Exists(Media.Combine("Band/Album/03 Song.flac")).Should().BeTrue();
        File.Exists(WatchedFolder.Combine("Drop/Album/upload.flac")).Should().BeFalse("the file is moved, not copied");
        Directory.Exists(WatchedFolder.Combine("Drop")).Should().BeFalse("emptied folders are removed");
        Directory.Exists(WatchedFolder.Path).Should().BeTrue();
        (await TrackAsync(done.TrackId))!.ReviewedAt.Should().BeNull("new songs are listed in the review");
    }

    [Test]
    public async Task ProcessAsync_FolderWithMoreFiles_KeepsTheFolderUntilItIsEmpty()
    {
        ImportItem item = await DropAsync(
            "Album/01.mp3",
            path => TestMediaGenerator.CreateAudioAsync(path, AudioFormat.Mp3, _songTags));
        await File.WriteAllBytesAsync(WatchedFolder.Combine("Album/02.mp3"), new byte[10]);

        await ProcessAsync(item);

        File.Exists(WatchedFolder.Combine("Album/02.mp3")).Should().BeTrue();
    }

    [TestCase("broken.mp3")]
    [TestCase("broken.flac")]
    public async Task ProcessAsync_BrokenFile_GoesIntoFailedWithTheReason(string name)
    {
        ImportItem item = await DropAsync($"Album/{name}", Corrupt);

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Rejected);
        done.ErrorCode.Should().Be(ImportErrorCode.Unreadable);
        done.FailedPath.Should().Be($"_failed/Album/{name}");
        File.Exists(WatchedFolder.Combine($"_failed/Album/{name}")).Should().BeTrue();
        string note = await File.ReadAllTextAsync(WatchedFolder.Combine($"_failed/Album/{name}.txt"));
        note.Should().Contain($"File: Album/{name}").And.Contain("Reason: unreadable");
        Directory.Exists(WatchedFolder.Combine("Album")).Should().BeFalse();
        Directory.EnumerateFileSystemEntries(Media.Path).Should().BeEmpty();
    }

    [Test]
    public async Task ProcessAsync_FileThatIsNoAudioOrVideo_GoesIntoFailed()
    {
        ImportItem item = await DropAsync("cover.jpg", path => TestMediaGenerator.CreateImageAsync(path, 8, 8));

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Rejected);
        done.ErrorCode.Should().Be(ImportErrorCode.UnsupportedFormat);
        done.FailedPath.Should().Be("_failed/cover.jpg");
        File.Exists(WatchedFolder.Combine("_failed/cover.jpg.txt")).Should().BeTrue();
    }

    [Test]
    public async Task ProcessAsync_NameAlreadyInFailed_GetsANumber()
    {
        WatchedFolder.CreateDirectory("_failed");
        await File.WriteAllTextAsync(WatchedFolder.Combine("_failed/broken.mp3"), "older");
        ImportItem item = await DropAsync("broken.mp3", Corrupt);

        ImportItem done = await ProcessAsync(item);

        done.FailedPath.Should().Be("_failed/broken (2).mp3");
        (await File.ReadAllTextAsync(WatchedFolder.Combine("_failed/broken.mp3"))).Should().Be("older");
        File.Exists(WatchedFolder.Combine("_failed/broken (2).mp3.txt")).Should().BeTrue();
    }

    [Test]
    public async Task ProcessAsync_ProtectedFile_GoesIntoFailed()
    {
        ImportItem item = await DropAsync("bought.m4a", path => TestMediaGenerator.CreateProtectedAudioAsync(path));

        ImportItem done = await ProcessAsync(item);

        done.ErrorCode.Should().Be(ImportErrorCode.Protected);
        (await File.ReadAllTextAsync(WatchedFolder.Combine("_failed/bought.m4a.txt")))
            .Should().Contain("Reason: protected");
    }

    [Test]
    public async Task ProcessAsync_FileChangedSinceItWasTaken_StaysForTheNextLook()
    {
        ImportItem item = await DropAsync(
            "Video.mp3",
            path => TestMediaGenerator.CreateAudioAsync(path, AudioFormat.Mp3, _songTags));
        await using (FileStream file = new(WatchedFolder.Combine("Video.mp3"), FileMode.Append))
        {
            file.Write(new byte[100]);
        }

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Failed);
        done.ErrorCode.Should().Be(ImportErrorCode.Incomplete);
        done.FailedPath.Should().BeNull();
        File.Exists(WatchedFolder.Combine("Video.mp3"))
            .Should()
            .BeTrue("the watcher takes it again once it is complete");
        Directory.Exists(WatchedFolder.Combine("_failed")).Should().BeFalse();
    }

    [Test]
    public async Task ProcessAsync_FileGoneBeforeItWasTaken_FailsWithoutAFileInFailed()
    {
        ImportItem item = await DropAsync(
            "Song.mp3",
            path => TestMediaGenerator.CreateAudioAsync(path, AudioFormat.Mp3, _songTags));
        File.Delete(WatchedFolder.Combine("Song.mp3"));

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Failed);
        done.ErrorCode.Should().Be(ImportErrorCode.FileMissing);
        done.FailedPath.Should().BeNull();
    }

    [Test]
    public async Task ProcessAsync_DuplicateWithReview_ImportsItAsPossibleDuplicate()
    {
        Track existing = await AddExistingSongAsync();
        ImportItem item = await DropAsync(
            "Song.flac",
            path => TestMediaGenerator.CreateAudioAsync(path, AudioFormat.Flac, _songTags, durationSeconds: 2));

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Imported);
        done.DuplicateTrackId.Should().Be(existing.Id);
        File.Exists(WatchedFolder.Combine("Song.flac")).Should().BeFalse();
    }

    [Test]
    public async Task ProcessAsync_DuplicateWithSkip_LeavesTheLibraryAndPutsItIntoFailed()
    {
        await SetDuplicateHandlingAsync(ImportDuplicateHandling.Skip);
        Track existing = await AddExistingSongAsync();
        ImportItem item = await DropAsync(
            "Song.flac",
            path => TestMediaGenerator.CreateAudioAsync(path, AudioFormat.Flac, _songTags, durationSeconds: 2));

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Rejected);
        done.ErrorCode.Should().Be(ImportErrorCode.Duplicate);
        done.DuplicateTrackId.Should().Be(existing.Id);
        done.FailedPath.Should().Be("_failed/Song.flac");
        (await File.ReadAllTextAsync(WatchedFolder.Combine("_failed/Song.flac.txt")))
            .Should().Contain("Reason: duplicate");
        Directory.Exists(Media.Combine("Band")).Should().BeFalse();
    }

    [Test]
    public async Task ProcessAsync_VideoOfASongWithAudioOnlyWithSkip_IsNoDuplicate()
    {
        await SetDuplicateHandlingAsync(ImportDuplicateHandling.Skip);
        await AddExistingSongAsync();
        ImportItem item = await DropAsync(
            "Song.mkv",
            path => TestMediaGenerator.CreateVideoAsync(path, VideoFormat.Mkv, 64, 48, _songTags, durationSeconds: 2),
            MediaFileKind.Video);

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Imported);
    }

    [Test]
    public async Task ProcessAsync_UploadedDuplicateWithSkip_IsStillImported()
    {
        await SetDuplicateHandlingAsync(ImportDuplicateHandling.Skip);
        await AddExistingSongAsync();
        ImportItem item = await StageAudioAsync("upload.flac", _songTags, AudioFormat.Flac, durationSeconds: 2);

        ImportItem done = await ProcessAsync(item);

        done.Status.Should().Be(ImportStatus.Imported, "the setting is one of the import folder");
        done.DuplicateTrackId.Should().NotBeNull();
    }

    [Test]
    public async Task RemoveAsync_WaitingFileOfTheImportFolder_IsNotRemoved()
    {
        ImportItem item = await DropAsync("Song.mp3", Corrupt);

        ImportRemoveStatus status = await InScopeAsync(services => services.GetRequiredService<IImportService>()
            .RemoveAsync(item.Id, new ImportViewer(Guid.NewGuid(), IsAdmin: true)));

        status.Should().Be(ImportRemoveStatus.InProgress);
        File.Exists(WatchedFolder.Combine("Song.mp3")).Should().BeTrue();
    }

    [Test]
    public async Task RemoveAsync_EndedFileOfTheImportFolder_KeepsTheFileInFailed()
    {
        ImportItem item = await ProcessAsync(await DropAsync("Song.mp3", Corrupt));

        ImportRemoveStatus status = await InScopeAsync(services => services.GetRequiredService<IImportService>()
            .RemoveAsync(item.Id, new ImportViewer(Guid.NewGuid(), IsAdmin: true)));

        status.Should().Be(ImportRemoveStatus.Removed);
        File.Exists(WatchedFolder.Combine("_failed/Song.mp3")).Should().BeTrue();
    }

    /// <summary>
    /// Creates a file in the import folder and hands it to the pipeline as the watcher does.
    /// </summary>
    private async Task<ImportItem> DropAsync(
        string relativePath,
        Func<string, Task> create,
        MediaFileKind kind = MediaFileKind.Audio)
    {
        string path = WatchedFolder.Combine(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await create(path);
        FileInfo file = new(path);
        IReadOnlyList<ImportItem> taken = await InScopeAsync(services => services
            .GetRequiredService<ImportFolderIntake>()
            .TakeAsync([new ImportFolderFile(relativePath, file.Length, file.LastWriteTimeUtc)]));
        ImportItem item = taken.Should().ContainSingle().Subject;
        item.Kind.Should().Be(kind);
        return item;
    }

    /// <summary>
    /// The same song as <see cref="_songTags"/> with another album, already in the library with an audio file.
    /// </summary>
    private async Task<Track> AddExistingSongAsync()
    {
        await TestMediaGenerator.CreateAudioAsync(
            Media.Combine("Old/Song.mp3"),
            AudioFormat.Mp3,
            new TestTags { Title = "Song", Artist = "Band" },
            durationSeconds: 2);
        await ScanAsync();
        await using WaveMpDbContext dbContext = CreateDbContext();
        return await dbContext.Tracks.AsNoTracking().SingleAsync();
    }

    private Task SetDuplicateHandlingAsync(ImportDuplicateHandling handling)
    {
        return InScopeAsync(services => services.GetRequiredService<IImportFolderSettingsService>()
            .UpdateAsync(new UpdateImportFolderSettingsCommand(DuplicateHandling: handling)));
    }

    private static Task Corrupt(string path)
    {
        TestMediaGenerator.CreateCorruptFile(path);
        return Task.CompletedTask;
    }
}
