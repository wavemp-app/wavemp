using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using WaveMP.Core.Imports.Folders;
using WaveMP.Core.Imports.Tests.Databases;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Services;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Imports.Tests.Folders;

/// <summary>
/// The watcher of the import folder: complete files become imports of the origin Folder, files that are still being
/// copied, hidden files and the folder _failed are left alone.
/// </summary>
[TestFixture]
public class ImportFolderWatcherTests : ImportDatabaseTestBase
{
    private static readonly TimeSpan _settle = TimeSpan.FromSeconds(5);

    protected override string DatabaseName => "wavemp_tests_imports_folder_watcher";

    private ImportFolderWatcher Watcher => Services.GetRequiredService<ImportFolderWatcher>();

    [Test]
    public async Task CheckAsync_FileThatKeepsItsSize_IsTakenAfterTheSettleTime()
    {
        string path = Write("Album/01 Song.mp3", 1000);

        TimeSpan wait = await Watcher.CheckAsync();
        IReadOnlyList<ImportItem> early = await ImportsAsync();
        Now += _settle;
        await Watcher.CheckAsync();

        wait.Should().Be(_settle, "the watcher looks again as soon as the file may have settled");
        early.Should().BeEmpty();
        ImportItem item = (await ImportsAsync()).Should().ContainSingle().Subject;
        item.Origin.Should().Be(ImportOrigin.Folder);
        item.OriginPath.Should().Be("Album/01 Song.mp3");
        item.FileName.Should().Be("01 Song.mp3");
        item.UserId.Should().BeNull();
        item.Status.Should().Be(ImportStatus.Queued);
        item.Size.Should().Be(1000);
        item.Kind.Should().Be(MediaFileKind.Audio);
        File.Exists(path).Should().BeTrue("the file stays in the import folder until the pipeline moves it");
        Watcher.Status.State.Should().Be(ImportFolderState.Watching);
        Watcher.Status.LastCheckedAt.Should().Be(Now);
    }

    [Test]
    public async Task CheckAsync_FileThatIsStillBeingCopied_IsTakenOnlyOnceItIsComplete()
    {
        string path = Write("Video.mkv", 1000);
        await Watcher.CheckAsync();

        Now += _settle;
        await using (FileStream file = new(path, FileMode.Append))
        {
            file.Write(new byte[500]);
        }

        await Watcher.CheckAsync();
        IReadOnlyList<ImportItem> whileCopying = await ImportsAsync();
        Now += _settle;
        await Watcher.CheckAsync();

        whileCopying.Should().BeEmpty();
        ImportItem item = (await ImportsAsync()).Should().ContainSingle().Subject;
        item.Size.Should().Be(1500);
        item.Kind.Should().Be(MediaFileKind.Video);
    }

    [Test]
    public async Task CheckAsync_FilesThatAreNoImports_AreLeftAlone()
    {
        Write(".hidden.mp3", 10);
        Write("Song.mp3.part", 10);
        Write("Song.crdownload", 10);
        Write("~$Song.mp3", 10);
        Write("Thumbs.db", 10);
        Write("@eaDir/Song.mp3", 10);
        Write(".recycle/Song.mp3", 10);
        Write("_failed/Old.mp3", 10);

        await TakeAsync();

        (await ImportsAsync()).Should().BeEmpty();
    }

    [Test]
    public async Task CheckAsync_FileThatAlreadyWaits_IsNotTakenTwice()
    {
        Write("Song.mp3", 10);
        await TakeAsync();

        // After a restart the watcher hands the file out again while its import still waits for the pipeline.
        await using (AsyncServiceScope scope = Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ImportFolderIntake>()
                .TakeAsync([new ImportFolderFile("Song.mp3", 10, DateTime.UtcNow)]);
        }

        (await ImportsAsync()).Should().ContainSingle();
    }

    [Test]
    public async Task CheckAsync_FileOfAnEndedImportThatComesBack_IsTakenAgain()
    {
        Write("Song.mp3", 10);
        await TakeAsync();
        ImportItem first = (await ImportsAsync()).Single();
        first.Status = ImportStatus.Imported;
        await UpdateAsync(first);
        File.Delete(WatchedFolder.Combine("Song.mp3"));
        await Watcher.CheckAsync();

        Write("Song.mp3", 20);
        await TakeAsync();

        (await ImportsAsync()).Should().HaveCount(2);
    }

    [Test]
    public async Task CheckAsync_Disabled_TakesNothing()
    {
        await SetAsync(new UpdateImportFolderSettingsCommand(Enabled: false, PollingIntervalSeconds: 120));
        Write("Song.mp3", 10);

        TimeSpan wait = await TakeAsync();

        wait.Should().Be(TimeSpan.FromSeconds(120));
        (await ImportsAsync()).Should().BeEmpty();
        Watcher.Status.State.Should().Be(ImportFolderState.Disabled);
    }

    [Test]
    public async Task CheckAsync_FolderMissing_ReportsItAndWaitsForThePollingInterval()
    {
        Directory.Delete(WatchedFolder.Path, recursive: true);

        TimeSpan wait = await Watcher.CheckAsync();

        wait.Should().Be(TimeSpan.FromSeconds(60));
        Watcher.Status.State.Should().Be(ImportFolderState.Missing);
    }

    [Test]
    public async Task CheckAsync_NothingWaits_LooksAgainAfterThePollingInterval()
    {
        await SetAsync(new UpdateImportFolderSettingsCommand(PollingIntervalSeconds: 30));

        TimeSpan wait = await Watcher.CheckAsync();

        wait.Should().Be(TimeSpan.FromSeconds(30));
    }

    [Test]
    public async Task GetStatusAsync_Always_CountsTheWaitingAndTheFailedFiles()
    {
        Write("Waiting.mp3", 10);
        await TakeAsync();
        Write("_failed/Broken.mp3", 10);
        Write("_failed/Broken.mp3.txt", 10);
        Write("_failed/Album/Other.flac", 10);

        ImportFolderStatus status = await InScopeAsync(
            services => services.GetRequiredService<IImportFolderService>().GetStatusAsync());

        status.Path.Should().Be(WatchedFolder.Path);
        status.State.Should().Be(ImportFolderState.Watching);
        status.WaitingCount.Should().Be(1);
        status.FailedCount.Should().Be(2);
    }

    [Test]
    public async Task GetStatusAsync_Disabled_ReportsItWithoutLookingIntoTheFolder()
    {
        await SetAsync(new UpdateImportFolderSettingsCommand(Enabled: false));

        ImportFolderStatus status = await InScopeAsync(
            services => services.GetRequiredService<IImportFolderService>().GetStatusAsync());

        status.State.Should().Be(ImportFolderState.Disabled);
        WriteProbe.DidNotReceiveWithAnyArgs().Probe(default!);
    }

    private string Write(string relativePath, int length)
    {
        string path = WatchedFolder.Combine(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[length]);
        return path;
    }

    /// <summary>
    /// Looks into the folder twice, the settle time apart, so every complete file is taken.
    /// </summary>
    private async Task<TimeSpan> TakeAsync()
    {
        await Watcher.CheckAsync();
        Now += _settle;
        return await Watcher.CheckAsync();
    }

    private Task SetAsync(UpdateImportFolderSettingsCommand command)
    {
        return InScopeAsync(
            services => services.GetRequiredService<IImportFolderSettingsService>().UpdateAsync(command));
    }

    private async Task<IReadOnlyList<ImportItem>> ImportsAsync()
    {
        Page<ImportItem> page = await InScopeAsync(services => services.GetRequiredService<IImportItemRepository>()
            .ListAsync(new ImportItemListQuery(0, 100)));
        return page.Items;
    }
}
